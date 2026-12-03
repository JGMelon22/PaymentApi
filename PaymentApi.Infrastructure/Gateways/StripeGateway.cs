using Microsoft.Extensions.Options;
using PaymentApi.Application.Contracts;
using PaymentApi.Application.Dtos;
using PaymentApi.Application.Options;
using PaymentApi.Application.Results;
using Stripe;

namespace PaymentApi.Infrastructure.Gateways;

public sealed class StripeGateway : IStripeGateway
{
    private readonly StripeClient _client;
    private readonly StripeOptions _options;

    public StripeGateway(IOptions<StripeOptions> options)
    {
        _options = options.Value;
        _client = new StripeClient(_options.SecretKey);
    }

    public async Task<GatewayResult> CreatePixPaymentAsync(CreatePaymentRequest request, string outTradeNo,
        CancellationToken ct)
    {
        try
        {
            var service = new PaymentIntentService(_client);

            // Stripe exige o valor em centavos
            var amountInCents = (long)(request.Amount * 100);

            var options = new PaymentIntentCreateOptions
            {
                Amount = amountInCents,
                Currency = "brl",
                AllowedPaymentMethodTypes = new List<string> { "pix" },

                // O Metadata é como o Webhook vai nos achar depois!
                Metadata = new Dictionary<string, string>
                {
                    { "out_trade_no", outTradeNo }
                },

                // Dados do cliente (exigidos para Pix no Brasil)
                PaymentMethodData = new PaymentIntentPaymentMethodDataOptions
                {
                    BillingDetails = new PaymentIntentPaymentMethodDataBillingDetailsOptions
                    {
                        Name = request.CustomerName,
                        Email = request.CustomerEmail
                    }
                }
            };

            // Adicionando o TaxId (CPF) - a API da Stripe para Pix exige isso.
            options.PaymentMethodData.BillingDetails.TaxId = request.CustomerDocument;

            var intent = await service.CreateAsync(options, cancellationToken: ct);

            // Extraindo os dados do QR Code do Pix
            var pixData = intent.NextAction?.PixDisplayQrCode;

            if (pixData == null)
                return new GatewayError(500, "pix_qrcode_missing", "Stripe did not return Pix QR code data.");

            return new GatewayPayment(
                intent.Id,
                pixData.Data,
                pixData.ImageUrlPng,
                pixData.ExpiresAt
            );
        }
        catch (StripeException ex)
        {
            // Se a Stripe recusar a criação (ex: CPF inválido, cartão recusado), cai aqui
            return new GatewayError((int)ex.HttpStatusCode, ex.StripeError.Code, ex.Message);
        }
    }

    public StripeWebhookPayload? ValidateAndParseWebhook(string rawBody, string stripeSignature)
    {
        try
        {
            var stripeEvent = EventUtility.ConstructEvent(
                rawBody,
                stripeSignature,
                _options.WebhookSecret,
                throwOnApiVersionMismatch: false
            );

            if (stripeEvent.Data.Object is not PaymentIntent intent)
                return null;

            var payload = new StripeWebhookPayload
            {
                Id = stripeEvent.Id,
                Type = stripeEvent.Type,
                Data = new StripeEventData
                {
                    Object = new StripePaymentIntentObject
                    {
                        Id = intent.Id,
                        Status = intent.Status,
                        Metadata = intent.Metadata ?? new Dictionary<string, string>()
                    }
                }
            };

            return payload;
        }
        catch (StripeException)
        {
            // Assinatura inválida ou malformada
            return null;
        }
    }
}