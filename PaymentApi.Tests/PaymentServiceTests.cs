using NSubstitute;
using PaymentApi.Application.Contracts;
using PaymentApi.Application.Dtos;
using PaymentApi.Application.Results;
using PaymentApi.Application.Services;
using PaymentApi.Domain.Entities;
using PaymentApi.Domain.Enums;

namespace PaymentApi.Tests;

public class PaymentServiceTests
{
    private IStripeGateway _gateway = null!;
    private IPaymentRepository _repository = null!;
    private PaymentService _service = null!;

    [SetUp]
    public void Setup()
    {
        _gateway = Substitute.For<IStripeGateway>();
        _repository = Substitute.For<IPaymentRepository>();
        _service = new PaymentService(_gateway, _repository);
    }

    [Test]
    public async Task Should_CreatePaymentWithPendingStatus_When_GatewaySucceeds()
    {
        // Arrange
        var gatewayPayment = new GatewayPayment("pi_123", "qr_code", "qr_url", DateTime.UtcNow.AddDays(1));
        _gateway.CreatePixPaymentAsync(Arg.Any<CreatePaymentRequest>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new GatewayResult(gatewayPayment));

        // Act
        var result = await _service.CreateAsync(CreateRequest(), CancellationToken.None);

        // Assert
        Assert.That(result.Value, Is.InstanceOf<CreatePaymentResponse>());
        Assert.That(((CreatePaymentResponse)result.Value).Status, Is.EqualTo(PaymentStatus.Pending));
        await _repository.Received(1).AddAsync(
            Arg.Is<Payment>(p => p.Status == PaymentStatus.Pending), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_ReturnGatewayError_When_GatewayFails()
    {
        // Arrange
        SetupGatewayFailure();

        // Act
        var result = await _service.CreateAsync(CreateRequest(), CancellationToken.None);

        // Assert
        Assert.That(result.Value, Is.InstanceOf<GatewayError>());
    }

    [Test]
    public async Task Should_PersistPaymentWithFailedStatus_When_GatewayFails()
    {
        // Arrange
        SetupGatewayFailure();

        // Act
        await _service.CreateAsync(CreateRequest(), CancellationToken.None);

        // Assert
        await _repository.Received(1).AddAsync(
            Arg.Is<Payment>(p => p.Status == PaymentStatus.Failed), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_ReturnPayment_When_GetByIdWithExistingId()
    {
        // Arrange
        var id = Guid.NewGuid();
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(new Payment { Id = id });

        // Act
        var result = await _service.GetByIdAsync(id, CancellationToken.None);

        // Assert
        Assert.That(result.Value, Is.InstanceOf<PaymentResponse>());
        Assert.That(((PaymentResponse)result.Value).Id, Is.EqualTo(id));
    }

    [Test]
    public async Task Should_ReturnNotFound_When_GetByIdWithUnknownId()
    {
        // Arrange
        _repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Payment?)null);

        // Act
        var result = await _service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        // Assert
        Assert.That(result.Value, Is.InstanceOf<NotFoundError>());
    }

    [Test]
    public async Task Should_ReturnValidationError_When_WebhookSignatureInvalid()
    {
        // Arrange
        _gateway.ValidateAndParseWebhook(Arg.Any<string>(), Arg.Any<string>()).Returns((StripeWebhookPayload?)null);

        // Act
        var result = await _service.HandleWebhookAsync("body", "sig", CancellationToken.None);

        // Assert
        Assert.That(result.Value, Is.InstanceOf<ValidationError>());
    }

    [Test]
    public async Task Should_ReturnNotFound_When_WebhookForUnknownOutTradeNo()
    {
        // Arrange
        SetupWebhook("payment_intent.succeeded", payment: null);

        // Act
        var result = await _service.HandleWebhookAsync("body", "sig", CancellationToken.None);

        // Assert
        Assert.That(result.Value, Is.InstanceOf<NotFoundError>());
    }

    [Test]
    public async Task Should_UpdateStatusToPaid_When_WebhookReportsSucceeded()
    {
        // Arrange
        var payment = new Payment { OutTradeNo = "PAY-1", Status = PaymentStatus.Pending };
        SetupWebhook("payment_intent.succeeded", payment);

        // Act
        await _service.HandleWebhookAsync("body", "sig", CancellationToken.None);

        // Assert
        Assert.That(payment.Status, Is.EqualTo(PaymentStatus.Paid));
        await _repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_NotChangeStatus_When_WebhookReceivedForAlreadyFinalPayment()
    {
        // Arrange
        var payment = new Payment { OutTradeNo = "PAY-1", Status = PaymentStatus.Paid };
        SetupWebhook("payment_intent.succeeded", payment);

        // Act
        await _service.HandleWebhookAsync("body", "sig", CancellationToken.None);

        // Assert
        Assert.That(payment.Status, Is.EqualTo(PaymentStatus.Paid));
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_IgnoreEvent_When_WebhookTypeIsNotHandled()
    {
        // Arrange
        var payment = new Payment { OutTradeNo = "PAY-1", Status = PaymentStatus.Pending };
        SetupWebhook("payment_intent.requires_action", payment);

        // Act
        await _service.HandleWebhookAsync("body", "sig", CancellationToken.None);

        // Assert
        Assert.That(payment.Status, Is.EqualTo(PaymentStatus.Pending));
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static CreatePaymentRequest CreateRequest() => new()
    {
        Amount = 100, CustomerName = "Teste", CustomerEmail = "t@t.com", CustomerDocument = "12345678909"
    };

    private void SetupGatewayFailure() =>
        _gateway.CreatePixPaymentAsync(Arg.Any<CreatePaymentRequest>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new GatewayResult(new GatewayError(400, "erro", "Falhou")));

    private void SetupWebhook(string eventType, Payment? payment)
    {
        var payload = new StripeWebhookPayload
        {
            Id = "evt_123",
            Type = eventType,
            Data = new StripeEventData
            {
                Object = new StripePaymentIntentObject
                {
                    Id = "pi_123",
                    Metadata = new Dictionary<string, string> { { "out_trade_no", "PAY-1" } }
                }
            }
        };

        _gateway.ValidateAndParseWebhook(Arg.Any<string>(), Arg.Any<string>()).Returns(payload);
        _repository.GetByOutTradeNoAsync("PAY-1", Arg.Any<CancellationToken>()).Returns(payment);
    }
}