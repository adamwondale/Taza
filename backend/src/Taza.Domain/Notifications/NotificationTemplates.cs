using System.Globalization;

namespace Taza.Domain.Notifications;

public sealed record NotificationTemplateContext(
    Guid? OrderId = null,
    string? OrderNo = null,
    Guid? TicketId = null,
    string? TicketNo = null,
    string? ItemCode = null,
    string? LocationName = null,
    decimal? Amount = null,
    string? Detail = null);

public sealed record RenderedNotification(string Title, string Body, string TelegramText);

public static class NotificationTemplates
{
    public static RenderedNotification Render(
        string eventType,
        string? language,
        bool canViewPrices,
        NotificationTemplateContext context)
    {
        var normalized = NotificationTypes.NormalizeType(eventType);
        var isAmharic = string.Equals(language?.Trim(), "am", StringComparison.OrdinalIgnoreCase);
        var link = BuildLink(normalized, context);
        var orderLabel = string.IsNullOrWhiteSpace(context.OrderNo) ? "order" : context.OrderNo.Trim();
        var itemCode = string.IsNullOrWhiteSpace(context.ItemCode) ? "item" : context.ItemCode.Trim();
        var ticketLabel = string.IsNullOrWhiteSpace(context.TicketNo) ? "ticket" : context.TicketNo.Trim();
        var formattedAmount = canViewPrices && context.Amount is { } amt
            ? $"{amt.ToString("N2", CultureInfo.InvariantCulture)} ETB"
            : null;

        var (title, message) = isAmharic
            ? RenderAmharic(normalized, orderLabel, itemCode, ticketLabel, formattedAmount, context.Detail)
            : RenderEnglish(normalized, orderLabel, itemCode, ticketLabel, formattedAmount, context.Detail);

        var body = $"{message} {link}";
        var telegramText = $"{title}\n{message} {link}";
        return new RenderedNotification(title, body, telegramText);
    }

    private static string BuildLink(string normalizedType, NotificationTemplateContext context) =>
        normalizedType switch
        {
            NotificationTypes.TicketCreated or NotificationTypes.TicketAssigned when context.TicketId is { } tid
                => $"/floor/tickets/{tid}",
            NotificationTypes.StockLow or NotificationTypes.StockOut or NotificationTypes.StockRecovered or NotificationTypes.DamageRequestPending
                => "/stock",
            _ when context.OrderId is { } oid
                => $"/orders/{oid}",
            _ when context.TicketId is { } tid
                => $"/floor/tickets/{tid}",
            _ => "/notifications",
        };

    private static (string Title, string Message) RenderEnglish(
        string eventType,
        string orderNo,
        string itemCode,
        string ticketNo,
        string? formattedAmount,
        string? detail) =>
        eventType switch
        {
            NotificationTypes.OrderCreated => (
                "Order created",
                $"New order {orderNo} was created."),
            NotificationTypes.DesignerAssigned => (
                "Designer assigned",
                $"You were assigned to design order {orderNo}."),
            NotificationTypes.DesignChangesRequested => (
                "Design changes requested",
                $"Changes were requested for order {orderNo}."),
            NotificationTypes.ProofUploaded => (
                "Proof uploaded",
                $"A new design proof was uploaded for order {orderNo}."),
            NotificationTypes.ClientDecisionLogged => (
                "Client decision logged",
                string.IsNullOrWhiteSpace(detail)
                    ? $"Client decision was logged for order {orderNo}."
                    : $"Client decision ({detail.Trim()}) was logged for order {orderNo}."),
            NotificationTypes.TicketCreated => (
                "Ticket created",
                $"Production ticket {ticketNo} was created for order {orderNo}."),
            NotificationTypes.TicketAssigned => (
                "Ticket assigned",
                $"Production ticket {ticketNo} for order {orderNo} was assigned."),
            NotificationTypes.SampleReady => (
                "Sample ready",
                $"Sample is ready for review on {orderNo}."),
            NotificationTypes.SampleApproved => (
                "Sample approved",
                $"Sample was approved for order {orderNo} and is ready to authorize."),
            NotificationTypes.ProductionCompleted => (
                "Production completed",
                $"Production completed for {orderNo}."),
            NotificationTypes.ReadyForDelivery => (
                "Ready for delivery",
                $"Order {orderNo} is ready for delivery."),
            NotificationTypes.StockLow => (
                $"Low stock {itemCode}",
                string.IsNullOrWhiteSpace(detail)
                    ? $"Stock is low for {itemCode}."
                    : detail.Trim()),
            NotificationTypes.StockOut => (
                $"Out of stock {itemCode}",
                string.IsNullOrWhiteSpace(detail)
                    ? $"Stock is out for {itemCode}."
                    : detail.Trim()),
            NotificationTypes.StockRecovered => (
                $"Stock recovered {itemCode}",
                string.IsNullOrWhiteSpace(detail)
                    ? $"Stock recovered for {itemCode}."
                    : detail.Trim()),
            NotificationTypes.MaterialShortage => (
                $"Shortage {itemCode}",
                string.IsNullOrWhiteSpace(detail)
                    ? $"Shortage on {orderNo} for {itemCode}."
                    : detail.Trim()),
            NotificationTypes.DamageRequestPending => (
                "Damage request pending",
                string.IsNullOrWhiteSpace(detail)
                    ? $"Damage request for {itemCode} is awaiting approval."
                    : detail.Trim()),
            NotificationTypes.DeadlineInTwoDays => (
                "Deadline in 2 days",
                $"Order {orderNo} is due in 2 days."),
            NotificationTypes.DeadlinePassed => (
                "Deadline passed",
                $"Order {orderNo} deadline has passed."),
            NotificationTypes.ClientDecisionPending => (
                "Client decision pending",
                $"No client decision recorded for order {orderNo} after 3 days."),
            NotificationTypes.PaymentReceived => (
                "Payment received",
                formattedAmount is not null
                    ? $"Payment of {formattedAmount} received for order {orderNo}."
                    : $"Payment received for order {orderNo}."),
            NotificationTypes.ChequeBounced => (
                "Cheque bounced",
                formattedAmount is not null
                    ? $"Order {orderNo}: cheque ({formattedAmount}) bounced."
                    : $"Order {orderNo}: cheque bounced."),
            NotificationTypes.CreditOverdue => (
                "Credit overdue",
                formattedAmount is not null
                    ? $"Order {orderNo} credit balance ({formattedAmount}) is overdue."
                    : $"Order {orderNo} credit is overdue."),
            _ => (
                "Notification",
                string.IsNullOrWhiteSpace(detail)
                    ? $"Update on {orderNo}."
                    : detail.Trim()),
        };

    private static (string Title, string Message) RenderAmharic(
        string eventType,
        string orderNo,
        string itemCode,
        string ticketNo,
        string? formattedAmount,
        string? detail) =>
        eventType switch
        {
            NotificationTypes.OrderCreated => (
                "አዲስ ትእዛዝ ተፈጥሯል",
                $"አዲስ ትእዛዝ {orderNo} ተፈጥሯል።"),
            NotificationTypes.DesignerAssigned => (
                "ዲዛይነር ተመድቧል",
                $"ለትእዛዝ {orderNo} ዲዛይን ተመድበዋል።"),
            NotificationTypes.DesignChangesRequested => (
                "የዲዛይን ለውጥ ተጠይቋል",
                $"ለትእዛዝ {orderNo} የዲዛይን ለውጥ ተጠይቋል።"),
            NotificationTypes.ProofUploaded => (
                "ፕሩፍ ተጭኗል",
                $"ለትእዛዝ {orderNo} አዲስ የዲዛይን ፕሩፍ ተጭኗል።"),
            NotificationTypes.ClientDecisionLogged => (
                "የደንበኛ ውሳኔ ተመዝግቧል",
                $"ለትእዛዝ {orderNo} የደንበኛ ውሳኔ ተመዝግቧል።"),
            NotificationTypes.TicketCreated => (
                "የምርት ቲኬት ተፈጥሯል",
                $"ለትእዛዝ {orderNo} ቲኬት {ticketNo} ተፈጥሯል።"),
            NotificationTypes.TicketAssigned => (
                "የምርት ቲኬት ተመድቧል",
                $"ለትእዛዝ {orderNo} ቲኬት {ticketNo} ተመድቧል።"),
            NotificationTypes.SampleReady => (
                "ናሙና ዝግጁ ነው",
                $"ለትእዛዝ {orderNo} ናሙና ለግምገማ ዝግጁ ነው።"),
            NotificationTypes.SampleApproved => (
                "ናሙና ጸድቋል",
                $"ለትእዛዝ {orderNo} ናሙና ጸድቋል።"),
            NotificationTypes.ProductionCompleted => (
                "ምርት ተጠናቋል",
                $"ለትእዛዝ {orderNo} ምርት ተጠናቋል።"),
            NotificationTypes.ReadyForDelivery => (
                "ለማድረስ ዝግጁ ነው",
                $"ትእዛዝ {orderNo} ለማድረስ ዝግጁ ነው።"),
            NotificationTypes.StockLow => (
                $"ዝቅተኛ ክምችት {itemCode}",
                $"የ {itemCode} ክምችት ዝቅ ብሏል።"),
            NotificationTypes.StockOut => (
                $"ክምችት አልቋል {itemCode}",
                $"የ {itemCode} ክምችት አልቋል።"),
            NotificationTypes.StockRecovered => (
                $"ክምችት ተመልሷል {itemCode}",
                $"የ {itemCode} ክምችት ተመልሷል።"),
            NotificationTypes.MaterialShortage => (
                $"የእቃ እጥረት {itemCode}",
                $"ለትእዛዝ {orderNo} የ {itemCode} እጥረት አለ።"),
            NotificationTypes.DamageRequestPending => (
                "የጉዳት ጥያቄ በመጠባበቅ ላይ",
                $"ለ {itemCode} የቀረበ የጉዳት ጥያቄ ፍቃድ ይጠብቃል።"),
            NotificationTypes.DeadlineInTwoDays => (
                "ማስረከቢያ በ2 ቀን ውስጥ",
                $"ትእዛዝ {orderNo} በ2 ቀን ውስጥ መድረስ አለበት።"),
            NotificationTypes.DeadlinePassed => (
                "የማስረከቢያ ቀን አልፏል",
                $"የትእዛዝ {orderNo} የማስረከቢያ ቀን አልፏል።"),
            NotificationTypes.ClientDecisionPending => (
                "የደንበኛ ውሳኔ ይጠበቃል",
                $"ለትእዛዝ {orderNo} ከ3 ቀን በኋላ የደንበኛ ውሳኔ አልተመዘገበም።"),
            NotificationTypes.PaymentReceived => (
                "ክፍያ ተቀብሏል",
                formattedAmount is not null
                    ? $"ለትእዛዝ {orderNo} {formattedAmount} ክፍያ ተቀብሏል።"
                    : $"ለትእዛዝ {orderNo} ክፍያ ተቀብሏል።"),
            NotificationTypes.ChequeBounced => (
                "ቼክ ተመልሷል",
                formattedAmount is not null
                    ? $"ትእዛዝ {orderNo}: ቼክ ({formattedAmount}) ተመልሷል።"
                    : $"ትእዛዝ {orderNo}: ቼክ ተመልሷል።"),
            NotificationTypes.CreditOverdue => (
                "ያለፈበት ብድር",
                formattedAmount is not null
                    ? $"የትእዛዝ {orderNo} ብድር ({formattedAmount}) ጊዜው አልፏል።"
                    : $"የትእዛዝ {orderNo} ብድር ጊዜው አልፏል።"),
            _ => (
                "ማሳወቂያ",
                string.IsNullOrWhiteSpace(detail)
                    ? $"በትእዛዝ {orderNo} ላይ አዲስ መረጃ አለ።"
                    : detail.Trim()),
        };
}
