using System.Net;
using System.Text;
using System.Text.Json;
using DelightsBoutique.Application.Abstractions;
using DelightsBoutique.Application.Common;
using DelightsBoutique.Application.Content.Dtos;
using DelightsBoutique.Application.Orders.Dtos;
using DelightsBoutique.Domain.Entities;
using DelightsBoutique.Domain.Enums;
using DelightsBoutique.Domain.Interfaces;
using DelightsBoutique.Domain.ValueObjects;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace DelightsBoutique.Application.Orders.Commands;

public class CreateOrderCommandHandler(
    IProductRepository products, ICustomerFlagRepository customerFlags, IPhoneNormalizer phoneNormalizer,
    IOrderIdGenerator orderIdGenerator, IOrderPricingService pricing, IOrderRepository orders,
    IOrderNotificationRepository notifications, ISiteContentRepository siteContent, INotificationQueue notificationQueue,
    ISiteUrlProvider siteUrlProvider)
    : IRequestHandler<CreateOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        var normalizedPhone = phoneNormalizer.Normalize(request.Phone);
        var customerFlag = await customerFlags.GetAsync(normalizedPhone, ct);
        var isWholesale = customerFlag?.Wholesale ?? false;

        var lines = new List<OrderLineInput>();
        for (var i = 0; i < request.Items.Count; i++)
        {
            var item = request.Items[i];
            var product = await products.GetEntityBySlugAsync(item.Slug, ct);
            if (product is null)
                throw new ValidationException([new ValidationFailure($"items[{i}].slug", $"Product '{item.Slug}' does not exist.")]);

            product.EnsureVariantAvailable(item.Size, item.Color); // ProductUnavailableException/ProductVariantUnavailableException -> 400

            var unitPrice = pricing.ResolveUnitPrice(product, item.Quantity, isWholesale);
            lines.Add(new OrderLineInput(product.Slug, product.Name, item.Quantity, unitPrice, item.Size, item.Color, product.ImageUrls.FirstOrDefault()));
        }

        var order = Order.Create(
            orderIdGenerator.NewId(), lines, request.CustomerName, normalizedPhone,
            request.Fulfillment, request.Address, request.PaymentMethod, request.Notes);

        await orders.AddAsync(order, ct);
        await notifications.AddAsync(OrderNotification.Create(order.Id, order.CustomerName, order.Subtotal), ct);
        await EnqueueAdminAlertAsync(order, ct);

        return OrderDtoMapper.ToDto(order);
    }

    // Fire-and-forget enqueue (never awaited downstream) so a slow email/WhatsApp provider
    // can't add latency to the checkout response — the one case in this codebase where
    // "blocking the response" is explicitly the thing being avoided, vs. OTP email which
    // stays synchronous by design.
    private async Task EnqueueAdminAlertAsync(Order order, CancellationToken ct)
    {
        var json = await siteContent.GetValueJsonAsync(SiteContentKey.SiteSettings, ct);
        if (json is null) return;

        var settings = JsonSerializer.Deserialize<SiteSettingsDto>(json, ContentJsonOptions.Default)!;

        var message = new NotificationMessage(
            RecipientEmail: settings.NotifyByEmail ? settings.NotificationEmail : null,
            RecipientPhone: settings.NotifyByWhatsapp ? settings.WhatsappNumber : null,
            Subject: $"New order {order.Id}",
            Body: BuildOrderEmailHtml(order));

        notificationQueue.Enqueue(message);
    }

    private static string Html(string? value) => WebUtility.HtmlEncode(value ?? "");

    private static string PaymentMethodLabel(PaymentMethod method) => method switch
    {
        PaymentMethod.BankTransfer => "Bank transfer",
        PaymentMethod.MobileMoney => "Mobile money",
        PaymentMethod.CashOnDeliveryOrPickup => "Payment confirms order",
        _ => method.ToString()
    };

    private const string Divider = "<hr style=\"border:none;border-top:1px solid #eee;margin:16px 0;\" />";
    private const string MetaLabelStyle = "color:#888;padding:6px 16px 6px 0;vertical-align:top;white-space:nowrap;";
    private const string MetaValueStyle = "padding:6px 0;vertical-align:top;";

    // Everything an owner needs to fulfill the order without opening the admin panel first —
    // every line item with its photo, product code (slug), size/color, quantity, and price,
    // plus how the customer wants to pay and receive it, plus a direct link back to the
    // order in the admin panel. User-supplied text (name, address, notes, product
    // name/variant) is HTML-encoded since it lands straight in an email body.
    private string BuildOrderEmailHtml(Order order)
    {
        var sb = new StringBuilder();
        sb.Append("<div style=\"font-family:Arial,Helvetica,sans-serif;color:#1a1a1a;max-width:600px;\">");

        sb.Append("<p style=\"font-weight:bold;font-size:14px;margin:0 0 20px;\">Delight&apos;s Boutique</p>");
        sb.Append($"<h1 style=\"font-size:28px;margin:0 0 4px;\">New order</h1>");
        sb.Append($"<p style=\"color:#888;margin:0 0 16px;\">{Html(order.Id)}</p>");
        sb.Append(Divider);

        sb.Append("<table style=\"width:100%;border-collapse:collapse;margin-bottom:4px;\">");
        sb.Append(MetaRow("Customer", $"{Html(order.CustomerName)} ({Html(order.Phone)})"));
        sb.Append(MetaRow("Fulfillment", order.Fulfillment == FulfillmentType.Delivery
            ? $"Delivery to {Html(order.Address)}"
            : "Pickup"));
        sb.Append(MetaRow("Payment", PaymentMethodLabel(order.PaymentMethod)));
        if (!string.IsNullOrWhiteSpace(order.Notes))
            sb.Append(MetaRow("Notes", Html(order.Notes)));
        sb.Append("</table>");
        sb.Append(Divider);

        foreach (var item in order.Items)
        {
            var photo = string.IsNullOrWhiteSpace(item.ImageUrl)
                ? "<div style=\"width:64px;height:64px;background:#f3f3f3;border-radius:6px;\"></div>"
                : $"<img src=\"{Html(item.ImageUrl)}\" width=\"64\" height=\"64\" style=\"object-fit:cover;border-radius:6px;display:block;\" alt=\"{Html(item.Name)}\" />";
            var variant = string.Join(" · ", new[]
            {
                string.Join(" / ", new[] { item.Size, item.Color }.Where(v => !string.IsNullOrWhiteSpace(v))),
                $"{item.Quantity} × GHS {item.UnitPrice:N2}"
            }.Where(v => !string.IsNullOrWhiteSpace(v)));

            sb.Append("<table style=\"width:100%;border-collapse:collapse;\"><tr>");
            sb.Append($"<td style=\"width:64px;padding-right:16px;vertical-align:top;\">{photo}</td>");
            sb.Append("<td style=\"vertical-align:top;\">");
            sb.Append($"<p style=\"font-weight:bold;margin:0;\">{Html(item.Name)}</p>");
            sb.Append($"<p style=\"color:#888;font-size:13px;margin:2px 0;\">{Html(item.Slug)}</p>");
            sb.Append($"<p style=\"color:#888;font-size:13px;margin:0;\">{Html(variant)}</p>");
            sb.Append("</td>");
            sb.Append($"<td style=\"text-align:right;font-weight:bold;vertical-align:top;white-space:nowrap;\">GHS {item.Quantity * item.UnitPrice:N2}</td>");
            sb.Append("</tr></table>");
            sb.Append(Divider);
        }

        sb.Append("<table style=\"width:100%;border-collapse:collapse;\">");
        sb.Append($"<tr><td style=\"color:#888;padding:4px 0;\">Subtotal</td><td style=\"text-align:right;padding:4px 0;\">GHS {order.Subtotal:N2}</td></tr>");
        sb.Append($"<tr><td style=\"font-weight:bold;font-size:16px;padding:4px 0;\">Total</td><td style=\"text-align:right;font-weight:bold;font-size:16px;padding:4px 0;\">GHS {order.Subtotal:N2}</td></tr>");
        sb.Append("</table>");

        var viewOrderUrl = BuildViewOrderUrl(order.Id);
        if (viewOrderUrl is not null)
            sb.Append($"<p style=\"margin-top:20px;\"><a href=\"{Html(viewOrderUrl)}\" style=\"font-weight:bold;text-decoration:underline;color:#1a1a1a;\">View order</a></p>");

        sb.Append("</div>");
        return sb.ToString();

        static string MetaRow(string label, string value) =>
            $"<tr><td style=\"{MetaLabelStyle}\">{label}</td><td style=\"{MetaValueStyle}\">{value}</td></tr>";
    }

    // Admin's own orders list already supports deep-linking to one order via ?highlight=
    // (auto-selects it on load) — reused here rather than inventing a dedicated order-detail
    // route. Omitted entirely (not a broken link) when Site:Url isn't configured yet.
    private string? BuildViewOrderUrl(string orderId) =>
        siteUrlProvider.BaseUrl is { } baseUrl ? $"{baseUrl}/admin/orders?highlight={orderId}" : null;
}
