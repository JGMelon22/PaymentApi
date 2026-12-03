# CONTEXT — Payment API (Desafio Juntos Se Faz)

**Status**: passo 1 de 11 — em andamento (última atualização: 2026-12-03)

> Documento de handoff entre sessões de desenvolvimento. Colar no início de um novo chat para retomar o contexto sem reescrever decisões.

## 1. Identidade do projeto

- **Desafio**: teste técnico Jr Backend da Juntos Se Faz
- **Prazo**: ~1 dia de implementação
- **Filosofia**: KISS, organizado, sem overengineering
- **Objetivo**: passar na vaga. Escopo enxuto e coeso > escopo amplo e pela metade.

## 2. Escopo

### Dentro do MVP
- Criar cobrança Pix via gateway **Pagsmile**
- Persistir pagamento no **Postgres**
- Consultar pagamento por id
- Receber **webhook** do Pagsmile e atualizar status
- Validar assinatura do webhook (SHA256)
- Idempotência simples em retries de webhook
- Swagger/OpenAPI
- Docker + deploy no Render
- Testes unitários do `PaymentService` (NUnit + NSubstitute)

### Fora do MVP (documentar como "trabalho futuro" no README)
- Boleto (enum e gateway preparados, mas fluxo não implementado)
- Cartão de crédito
- Autenticação de usuário final
- Painel/admin
- Retry policy / circuit breaker no HttpClient (Polly)

## 3. Stack e convenções

| Item | Decisão |
|---|---|
| Runtime | .NET 11 |
| API | Minimal APIs, endpoints em **classe estática** com métodos `internal` (padrão do repo `StudentsNHibernateDemo`) |
| Arquitetura | Service Pattern (sem MediatR, sem CQRS) |
| Validação | **Data Annotations** nos DTOs |
| Controle de fluxo | **Union Types** (.NET 11), conforme artigo do Milan Jovanović |
| ORM | EF Core + `Npgsql.EntityFrameworkCore.PostgreSQL` |
| HTTP cliente | **TypedClient** (`AddHttpClient<IPagsmileGateway, PagsmileGateway>`) |
| Config dev | **User Secrets** no projeto `PaymentApi.Api` |
| Config prod | Variáveis de ambiente no Render (`Pagsmile__AppId`, etc.) |
| Testes | **NUnit + NSubstitute**, padrão **AAA** |
| Nomenclatura teste | `Should_ExpectedBehavior_When_StateUnderTest` |
| Commits | Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `chore:`) |
| Container | Dockerfile multi-stage, .NET 11 
| Commits | Conventional Commits (tipo/escopo em EN, descrição em PT-BR: `chore: configura estrutura inicial`) |

## 4. Estrutura de pastas

    PaymentApi/
    ├── src/
    │   ├── PaymentApi.Api/
    │   │   ├── Endpoints/
    │   │   │   ├── PaymentEndpoint.cs        # static class, internal methods
    │   │   │   └── WebhookEndpoint.cs
    │   │   ├── Program.cs
    │   │   ├── appsettings.json
    │   │   └── PaymentApi.Api.csproj         # UserSecretsId aqui
    │   ├── PaymentApi.Application/
    │   │   ├── Services/
    │   │   │   └── PaymentService.cs
    │   │   ├── Contracts/
    │   │   │   ├── IPaymentGateway.cs
    │   │   │   ├── IPaymentRepository.cs
    │   │   │   └── IPagsmileGateway.cs
    │   │   ├── Dtos/
    │   │   │   ├── CreatePaymentRequest.cs
    │   │   │   ├── CreatePaymentResponse.cs
    │   │   │   ├── PaymentResponse.cs
    │   │   │   └── PagsmileWebhookPayload.cs
    │   │   ├── Results/
    │   │   │   ├── PaymentResult.cs          # union
    │   │   │   ├── GatewayResult.cs          # union
    │   │   │   └── Errors.cs                 # ValidationError, GatewayError, NotFoundError
    │   │   └── Options/
    │   │       └── PagsmileOptions.cs
    │   ├── PaymentApi.Domain/
    │   │   ├── Entities/
    │   │   │   └── Payment.cs
    │   │   └── Enums/
    │   │       ├── PaymentStatus.cs
    │   │       └── PaymentMethod.cs
    │   └── PaymentApi.Infrastructure/
    │       ├── Persistence/
    │       │   ├── AppDbContext.cs
    │       │   └── PaymentRepository.cs
    │       └── Gateways/
    │           ├── PagsmileGateway.cs
    │           └── Models/                    # DTOs internos do Pagsmile
    ├── tests/
    │   └── PaymentApi.Tests/
    │       ├── PaymentServiceTests.cs
    │       └── PagsmileGatewayTests.cs
    ├── docs/
    │   ├── CONTEXT.md                         # este arquivo
    │   └── ARCHITECTURE.md                    # a criar após contratos
    ├── .env.example
    ├── Dockerfile
    ├── README.md
    └── PaymentApi.sln

## 5. Modelo de domínio

### Enums

    public enum PaymentStatus { Pending, Paid, Expired, Failed }
    public enum PaymentMethod { Pix, Boleto }   // Boleto: futuro

### Entidade `Payment`

    public class Payment
    {
        public Guid Id { get; set; }
        public string OutTradeNo { get; set; }       // correlation id nosso, único
        public decimal Amount { get; set; }
        public PaymentStatus Status { get; set; }
        public PaymentMethod Method { get; set; }
        public string? GatewayTransactionId { get; set; }
        public string? QrCode { get; set; }          // payload copia-e-cola Pix
        public string? QrCodeImageUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

**Índices**: `OutTradeNo` único; `GatewayTransactionId` indexado.

## 6. Contratos

### Union types (.NET 11)

    // Application/Results/PaymentResult.cs
    public readonly union PaymentResult(
        CreatePaymentResponse Created,
        PaymentResponse Found,
        ValidationError Validation,
        NotFoundError NotFound,
        GatewayError Gateway
    );

    // Application/Results/GatewayResult.cs
    public readonly union GatewayResult(
        GatewayPayment Success,
        GatewayError Failure
    );

    // Application/Results/Errors.cs
    public sealed record ValidationError(string Field, string Message);
    public sealed record NotFoundError(string Resource, string Identifier);
    public sealed record GatewayError(int StatusCode, string Code, string Message);

    public sealed record GatewayPayment(
        string TransactionId,
        string QrCode,
        string QrCodeImageUrl,
        DateTime ExpiresAt
    );

### DTOs (com Data Annotations)

    public sealed class CreatePaymentRequest
    {
        [Required, Range(1.00, 100000.00)]
        public decimal Amount { get; init; }

        [Required, MaxLength(120)]
        public string CustomerName { get; init; } = string.Empty;

        [Required, EmailAddress]
        public string CustomerEmail { get; init; } = string.Empty;

        [Required, StringLength(14, MinimumLength = 11)]
        public string CustomerDocument { get; init; } = string.Empty; // CPF

        [MaxLength(200)]
        public string? Description { get; init; }
    }

    public sealed record CreatePaymentResponse(
        Guid Id,
        string OutTradeNo,
        PaymentStatus Status,
        string QrCode,
        string QrCodeImageUrl,
        DateTime ExpiresAt
    );

    public sealed record PaymentResponse(
        Guid Id,
        string OutTradeNo,
        decimal Amount,
        PaymentStatus Status,
        PaymentMethod Method,
        string? QrCode,
        string? QrCodeImageUrl,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        DateTime? ExpiresAt
    );

    public sealed class PagsmileWebhookPayload
    {
        [Required] public string AppId { get; init; } = string.Empty;
        [Required] public string OutTradeNo { get; init; } = string.Empty;
        [Required] public string Status { get; init; } = string.Empty;
        [Required] public string Sign { get; init; } = string.Empty;
        // demais campos do payload do Pagsmile (transaction_id, amount, etc.)
    }

### Interfaces

    public interface IPaymentRepository
    {
        Task AddAsync(Payment payment, CancellationToken ct);
        Task<Payment?> GetByOutTradeNoAsync(string outTradeNo, CancellationToken ct);
        Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct);
        Task SaveChangesAsync(CancellationToken ct);
    }

    public interface IPaymentGateway
    {
        Task<GatewayResult> CreatePixPaymentAsync(Payment payment, CancellationToken ct);
    }

    public interface IPagsmileGateway : IPaymentGateway
    {
        bool ValidateWebhookSignature(PagsmileWebhookPayload payload);
    }

### `PaymentService` (Application)

    public interface IPaymentService
    {
        Task<PaymentResult> CreateAsync(CreatePaymentRequest request, CancellationToken ct);
        Task<PaymentResult> GetByIdAsync(Guid id, CancellationToken ct);
        Task<PaymentResult> HandleWebhookAsync(PagsmileWebhookPayload payload, CancellationToken ct);
    }

## 7. Endpoints (Minimal API, classe estática + `internal`)

    internal static class PaymentEndpoint
    {
        internal static IEndpointRouteBuilder MapPaymentEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/payments").WithTags("Payments");

            group.MapPost("/", CreatePaymentAsync)
                 .WithName("CreatePayment")
                 .Produces<CreatePaymentResponse>(StatusCodes.Status201Created)
                 .ProducesValidationProblem()
                 .ProducesProblem(StatusCodes.Status502BadGateway);

            group.MapGet("/{id:guid}", GetPaymentAsync)
                 .WithName("GetPayment")
                 .Produces<PaymentResponse>()
                 .ProducesProblem(StatusCodes.Status404NotFound);

            return app;
        }

        internal static async Task<IResult> CreatePaymentAsync(
            CreatePaymentRequest request,
            IPaymentService service,
            CancellationToken ct) { /* switch no PaymentResult */ }

        internal static async Task<IResult> GetPaymentAsync(
            Guid id,
            IPaymentService service,
            CancellationToken ct) { /* switch no PaymentResult */ }
    }

    internal static class WebhookEndpoint
    {
        internal static IEndpointRouteBuilder MapWebhookEndpoints(this IEndpointRouteBuilder app)
        {
            app.MapPost("/webhooks/pagsmile", HandlePagsmileWebhookAsync)
               .WithTags("Webhooks")
               .AllowAnonymous()
               .Produces(StatusCodes.Status200OK)
               .ProducesProblem(StatusCodes.Status400BadRequest);
            return app;
        }

        internal static async Task<IResult> HandlePagsmileWebhookAsync(
            PagsmileWebhookPayload payload,
            IPaymentService service,
            CancellationToken ct) { /* switch no PaymentResult */ }
    }

**Mapeamento union → IResult** (dentro do switch):
- `Created` → `Results.Created($"/payments/{r.Id}", r)`
- `Found` → `Results.Ok(r)`
- `Validation` → `Results.ValidationProblem(...)` (400)
- `NotFound` → `Results.Problem(..., statusCode: 404)`
- `Gateway` → `Results.Problem(..., statusCode: 502)`

## 8. Fluxo de pagamento

### Happy path — criação
1. `POST /payments` recebe `CreatePaymentRequest`, Data Annotations validam.
2. `PaymentService.CreateAsync`:
   - Gera `OutTradeNo` (ex: `PAY-{Guid:N}`).
   - Cria `Payment` com `Status = Pending`, `Method = Pix`.
   - `IPaymentGateway.CreatePixPaymentAsync` (TypedClient → Pagsmile).
   - Se `GatewayResult.Success`: preenche `GatewayTransactionId`, `QrCode`, `QrCodeImageUrl`, `ExpiresAt`; persiste; retorna `Created`.
   - Se `GatewayResult.Failure`: persiste com `Status = Failed`; retorna `Gateway`.
3. Resposta 201 com `CreatePaymentResponse`.

### Webhook — atualização de status
1. `POST /webhooks/pagsmile` recebe `PagsmileWebhookPayload`.
2. `PaymentService.HandleWebhookAsync`:
   - `IPagsmileGateway.ValidateWebhookSignature(payload)` — SHA256.
     - Inválida → `ValidationError` (400).
   - Busca `Payment` por `OutTradeNo`.
     - Não encontrado → `NotFoundError` (404).
   - **Idempotência**: se `Payment.Status` já é final (`Paid`, `Expired`, `Failed`), retorna 200 sem alterar.
   - Mapeia `payload.Status` → `PaymentStatus` e atualiza `UpdatedAt`.
   - `SaveChangesAsync`.
   - Retorna 200.

## 9. Configuração

### `PagsmileOptions`

    public sealed class PagsmileOptions
    {
        public const string SectionName = "Pagsmile";
        public string BaseUrl { get; init; } = string.Empty;   // gateway-test.pagsmile.com
        public string AppId { get; init; } = string.Empty;
        public string SecurityKey { get; init; } = string.Empty; // Basic Auth
        public string AppKey { get; init; } = string.Empty;      // assinatura webhook
        public string NotifyUrl { get; init; } = string.Empty;   // URL pública do webhook
    }

### `.env.example`

    Pagsmile__BaseUrl=https://gateway-test.pagsmile.com
    Pagsmile__AppId=
    Pagsmile__SecurityKey=
    Pagsmile__AppKey=
    Pagsmile__NotifyUrl=
    ConnectionStrings__Default=Host=localhost;Port=5432;Database=payments;Username=postgres;Password=postgres
    ASPNETCORE_ENVIRONMENT=Development

### User Secrets (dev)

    dotnet user-secrets init --project src/PaymentApi.Api
    dotnet user-secrets set "Pagsmile:AppId" "..." --project src/PaymentApi.Api
    dotnet user-secrets set "Pagsmile:SecurityKey" "..." --project src/PaymentApi.Api
    dotnet user-secrets set "Pagsmile:AppKey" "..." --project src/PaymentApi.Api

## 10. Testes (NUnit + NSubstitute, AAA)

Nomenclatura: `Should_ExpectedBehavior_When_StateUnderTest`

### `PaymentServiceTests`

| Teste | Cobre |
|---|---|
| `Should_CreatePaymentWithPendingStatus_When_GatewaySucceeds` | happy path criação |
| `Should_ReturnGatewayError_When_GatewayFails` | falha do gateway |
| `Should_PersistPaymentWithFailedStatus_When_GatewayFails` | persistência em falha |
| `Should_ReturnPayment_When_GetByIdWithExistingId` | leitura OK |
| `Should_ReturnNotFound_When_GetByIdWithUnknownId` | 404 |
| `Should_UpdateStatusToPaid_When_WebhookReportsPaid` | webhook feliz |
| `Should_ReturnValidationError_When_WebhookSignatureInvalid` | assinatura inválida |
| `Should_ReturnNotFound_When_WebhookForUnknownOutTradeNo` | correlação |
| `Should_NotChangeStatus_When_WebhookReceivedForAlreadyFinalPayment` | idempotência |

### `PagsmileGatewayTests` (opcional, se sobrar tempo)

| Teste | Cobre |
|---|---|
| `Should_BuildCorrectPayload_When_CreatingPixPayment` | payload |
| `Should_ReturnGatewayError_When_GatewayRespondsNon2xx` | tratamento HTTP |
| `Should_ValidateSignature_When_PayloadUntampered` | SHA256 OK |
| `Should_RejectSignature_When_PayloadTampered` | SHA256 inválido |

## 11. Decisões travadas (log)

- **Pix apenas, Boleto como futuro**: prazo curto; Boleto exige campos extras e fluxo de resposta diferente. Enum já contempla `Boleto`.
- **Webhook incluído**: requisito de "controle de estados" fica crível; Pagsmile já suporta nativamente com retry.
- **Assinatura SHA256 validada**: barato, conta ponto, evita webhook forjado.
- **Idempotência simples**: se `Status` já é final, webhook é no-op. Sem tabela de eventos processados (overkill para MVP).
- **Service Pattern sem repositório genérico**: `IPaymentRepository` fino (só métodos usados) para manter testabilidade com NSubstitute.
- **Union Types**: substitui Result pattern; a API serializa direto para JSON body (funciona para POST/GET com body; não funciona para route/query).
- **User Secrets + env vars**: mesmo binding, `Pagsmile:AppId` ↔ `Pagsmile__AppId`.
- **Migrations do EF Core**: padrão de mercado; `context.Database.Migrate()` no startup garante schema no Render. Migrations commitadas no repo.
- - **Commits semânticos em PT-BR**: tipo e escopo em inglês (padrão Conventional Commits), descrição em português.

## 12. Checklist antes de entregar

- [ ] `dotnet build` limpo (sem warnings relevantes)
- [ ] `dotnet test` verde
- [ ] Swagger acessível em `/swagger`
- [ ] `.env.example` completo
- [ ] README com todas as seções do edital
- [ ] Dockerfile builda e roda
- [ ] Deploy no Render funcionando
- [ ] Commits em Conventional Commits (não squashar tudo em um)
- [ ] `docs/ARCHITECTURE.md` escrito (diagrama de camadas + fluxo)
- [ ] Seção "uso de IA" no README (se usar)
- [ ] Webhook testado com payload fake (curl ou teste unitário)
- [ ] Migration `InitialCreate` commitada e `Database.Migrate()` no startup

## 13. Próximos passos (ordem de execução)

1. Criar solution + projetos + referências (Api e Tests criados; faltam os 3 class libs)
2. Domain (enums + `Payment`)
3. Application (DTOs, interfaces, unions, errors, `PaymentService`)
4. Infrastructure (DbContext, repository, `PagsmileGateway`, `PagsmileOptions`)
5. Migration inicial (`dotnet ef migrations add InitialCreate`) + `Database.Migrate()` no Program.cs
6. Api (`Program.cs`, endpoints, DI, Swagger, Data Annotations)
7. Testes (`PaymentServiceTests` primeiro)
8. Dockerfile + `.env.example`
9. README + `ARCHITECTURE.md`
10. Deploy no Render
11. Revisão final + commits