namespace Taza.Application.Features.Profile;

public sealed record UpdateMeCommand(string? Language = null, string? CalendarPref = null);
