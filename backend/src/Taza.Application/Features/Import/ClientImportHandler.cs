using Taza.Application.Common.Auth;
using Taza.Application.Common.Behaviors;
using Taza.Application.Features.Clients;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Users;

namespace Taza.Application.Features.Import;

public sealed class ClientImportHandler(
    ICurrentUser currentUser,
    IImportSpreadsheetReader reader,
    IClientRepository clients,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<ImportResultDto>> HandleAsync(
        Stream stream,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        if (currentUser.Role != Role.SecondManager)
        {
            return Result.Failure<ImportResultDto>(
                new DomainError("AUTH_FORBIDDEN", "Only the Second Manager may import clients."));
        }

        var readResult = await reader.ReadClientsAsync(stream, cancellationToken);
        if (!readResult.IsSuccess)
        {
            return Result.Failure<ImportResultDto>(readResult.Error!);
        }

        var rows = readResult.Value;
        var errors = new List<ImportRowError>();
        var phoneRows = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var prepared = new List<(ClientImportRow Row, ClientType Type, string NormalizedPhone)>(rows.Count);

        foreach (var row in rows)
        {
            var rowValid = true;

            if (string.IsNullOrWhiteSpace(row.Name))
            {
                errors.Add(new ImportRowError(row.Row, "name", "Client name is required."));
                rowValid = false;
            }

            ClientType parsedType = default;
            if (string.IsNullOrWhiteSpace(row.Type)
                || !Enum.TryParse(row.Type.Trim(), ignoreCase: true, out parsedType)
                || !Enum.IsDefined(parsedType))
            {
                errors.Add(new ImportRowError(row.Row, "type", "Client type must be individual or company."));
                rowValid = false;
            }

            var normalizedPhone = PhoneNormalizer.Normalize(row.Phone);
            if (normalizedPhone is null)
            {
                errors.Add(new ImportRowError(row.Row, "phone", "Invalid Ethiopian phone number format."));
                rowValid = false;
            }
            else
            {
                if (!phoneRows.TryGetValue(normalizedPhone, out var existingRows))
                {
                    existingRows = [];
                    phoneRows[normalizedPhone] = existingRows;
                }

                existingRows.Add(row.Row);
            }

            if (row.CreditLimit is < 0m)
            {
                errors.Add(new ImportRowError(row.Row, "creditLimit", "Credit limit cannot be negative."));
                rowValid = false;
            }

            if (rowValid && normalizedPhone is not null)
            {
                prepared.Add((row, parsedType, normalizedPhone));
            }
        }

        foreach (var (phone, collidingRows) in phoneRows)
        {
            if (collidingRows.Count <= 1)
            {
                continue;
            }

            var rowList = string.Join(", ", collidingRows.Order());
            foreach (var rowNum in collidingRows)
            {
                errors.Add(new ImportRowError(
                    rowNum,
                    "phone",
                    $"Duplicate phone number '{phone}' found in rows {rowList}."));
            }
        }

        var distinctPhones = phoneRows.Keys.ToList();
        if (distinctPhones.Count > 0)
        {
            var existingClients = await clients.FindPotentialDuplicatesAsync(
                distinctPhones,
                normalizedTin: null,
                excludeClientId: null,
                cancellationToken);

            var existingPhoneSet = existingClients
                .SelectMany(c => c.NormalizedPhones)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var (phone, rowNums) in phoneRows)
            {
                if (!existingPhoneSet.Contains(phone))
                {
                    continue;
                }

                foreach (var rowNum in rowNums)
                {
                    errors.Add(new ImportRowError(
                        rowNum,
                        "phone",
                        $"Phone number '{phone}' already exists in the system."));
                }
            }
        }

        if (dryRun || errors.Count > 0)
        {
            var orderedErrors = errors
                .OrderBy(e => e.Row)
                .ThenBy(e => e.Field, StringComparer.Ordinal)
                .ToList();
            return Result.Success(new ImportResultDto(dryRun, rows.Count, 0, orderedErrors));
        }

        var now = timeProvider.GetUtcNow();
        var toCreate = new List<Client>(prepared.Count);
        foreach (var (row, type, normalizedPhone) in prepared)
        {
            var clientResult = Client.Create(
                name: row.Name!,
                type: type,
                phones: [normalizedPhone],
                contactPerson: row.ContactPerson,
                telegram: row.Telegram,
                whatsApp: row.WhatsApp,
                email: row.Email,
                address: row.Address,
                tin: row.Tin,
                creditLimit: row.CreditLimit,
                notes: row.Notes,
                createdAt: now);

            if (!clientResult.IsSuccess)
            {
                errors.Add(new ImportRowError(row.Row, "row", clientResult.Error!.Message));
                continue;
            }

            toCreate.Add(clientResult.Value);
        }

        if (errors.Count > 0)
        {
            return Result.Success(new ImportResultDto(false, rows.Count, 0, errors));
        }

        await unitOfWork.WithTransactionAsync(async ct =>
        {
            foreach (var client in toCreate)
            {
                await clients.AddAsync(client, ct);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

        return Result.Success(new ImportResultDto(false, rows.Count, toCreate.Count, []));
    }
}
