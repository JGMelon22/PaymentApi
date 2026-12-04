# CONTEXT — Payment API (Desafio Juntos Se Faz)

**Status**: passo 8 de 11 — Testes concluídos. Dockerfile pronto. Falta Render e README.

> Documento de handoff entre sessões de desenvolvimento. Colar no início de um novo chat para retomar o contexto sem reescrever decisões.

## 1. Identidade do projeto

- **Desafio**: teste técnico Jr Backend da Juntos Se Faz
- **Prazo**: ~1 dia de implementação
- **Filosofia**: KISS, organizado, sem overengineering
- **Objetivo**: passar na vaga. Escopo enxuto e coeso > escopo amplo e pela metade.

## 2. Escopo

### Dentro do MVP
- Criar cobrança Pix via gateway **Stripe** (`PaymentIntent` + `payment_method_types: ['pix']`)
- Persistir pagamento no **Postgres**
- Consultar pagamento por id
- Receber **webhook da Stripe** (`payment_intent.succeeded`, `payment_intent.payment_failed` etc.) e atualizar status
- Validar assinatura do webhook via Stripe SDK (`EventUtility.ConstructEvent`) com o header `Stripe-Signature` e o `WebhookSecret`
- Idempotência simples em retries de webhook
- Swagger/OpenAPI
- Docker + deploy no Render
- Testes unitários do `PaymentService` (NUnit + NSubstitute)

### Fora do MVP (documentar como "trabalho futuro" no README)
- Boleto (enum e gateway preparados, mas fluxo não implementado)
- Cartão de crédito
- Autenticação de usuário final
- Painel/admin
- Retry policy customizada / circuit breaker (Polly) — o SDK da Stripe já faz retries básicos

## 3. Stack e convenções

| Item | Decisão |
|---|---|
| Runtime | .NET 11 |
| API | Minimal APIs, endpoints em **classe estática** com métodos `internal` (padrão do repo `StudentsNHibernateDemo`) |
| Arquitetura | Service Pattern (sem MediatR, sem CQRS) |
| Validação | **Data Annotations** nos DTOs |
| Controle de fluxo | **Union Types** (.NET 11), conforme artigo do Milan Jovanović |
| ORM | EF Core + `Npgsql.EntityFrameworkCore.PostgreSQL` |
| Cliente do gateway | **Stripe SDK oficial (`Stripe.net`)**: `StripeClient` registrado via DI, sem `HttpClient` manual (o SDK já lida com retries e assinatura de webhook) |
| Abstração | `StripeGateway` implementa `IStripeGateway : IPaymentGateway` (mantém o padrão de interface) |
| Config dev | **User Secrets** no projeto `PaymentApi.Api` |
| Config prod | Variáveis de ambiente no Render (`Stripe__SecretKey`, etc.) |
| Testes | **NUnit + NSubstitute**, padrão **AAA** |
| Nomenclatura teste | `Should_ExpectedBehavior_When_StateUnderTest` |
| Container | Dockerfile multi-stage, .NET 11 |
| Commits | Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `chore:`); tipo/escopo em EN, descrição em PT-BR: `chore: configura estrutura inicial` |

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
    │   │   │   ├── IPaymentService.cs
    │   │   │   └── PaymentService.cs
    │   │   ├── Contracts/
    │   │   │   ├── IPaymentGateway.cs
    │   │   │   ├── IPaymentRepository.cs
    │   │   │   └── IStripeGateway.cs
    │   │   ├── Dtos/
    │   │   │   ├── CreatePaymentRequest.cs
    │   │   │   ├── CreatePaymentResponse.cs
    │   │   │   ├── PaymentResponse.cs
    │   │   │   ├── StripeEventData.cs
    │   │   │   ├── StripePaymentIntentObject.cs
    │   │   │   └── StripeWebhookPayload.cs
    │   │   ├── Results/
    │   │   │   ├── PaymentResult.cs          # union
    │   │   │   ├── GatewayResult.cs          # union
    │   │   │   ├── WebhookEventResult.cs     # union
    │   │   │   ├── ValidationError.cs
    │   │   │   ├── NotFoundError.cs
    │   │   │   ├── GatewayError.cs
    │   │   │   └── GatewayPayment.cs
    │   │   └── Options/
    │   │       └── StripeOptions.cs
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
    │           └── StripeGateway.cs
    ├── tests/
    │   └── PaymentApi.Tests/
    │       ├── PaymentServiceTests.cs
    ├── docs/
    │   ├── CONTEXT.md
    │   └── ARCHITECTURE.md
    ├── .env.example
    ├── Dockerfile
    ├── README.md
    └── PaymentApi.slnx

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
        public string? GatewayTransactionId { get; set; }  // PaymentIntent.Id (pi_...)
        public string? QrCode { get; set; }          // payload copia-e-cola Pix
        public string? QrCodeImageUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

**Índices**: `OutTradeNo` único; `GatewayTransactionId` indexado.

> Opcional: renomear `GatewayTransactionId` → `StripePaymentIntentId` para clareza. Se renomear, ajustar também Application, Infrastructure e a migration. Decisão atual: **manter** `GatewayTransactionId` (a entidade continua agnóstica de gateway).

## 6. Contratos

### Union types (.NET 11)

    // Application/Results/PaymentResult.cs
    public union PaymentResult(
        CreatePaymentResponse,
        PaymentResponse,
        ValidationError,
        NotFoundError,
        GatewayError
    );

    // Application/Results/GatewayResult.cs
    public union GatewayResult(
        GatewayPayment,
        GatewayError
    );

    // Application/Results/WebhookEventResult.cs
    public union WebhookEventResult(
        StripeWebhookPayload,
        ValidationError
    );

### Errors e Tipos Auxiliares (1 tipo por arquivo)

    // Application/Results/ValidationError.cs
    public sealed record ValidationError(string Field, string Message);

    // Application/Results/NotFoundError.cs
    public sealed record NotFoundError(string Resource, string Identifier);

    // Application/Results/GatewayError.cs
    public sealed record GatewayError(int StatusCode, string Code, string Message);

    // Application/Results/GatewayPayment.cs
    public sealed record GatewayPayment(
        string TransactionId,      // PaymentIntent.Id (pi_...)
        string QrCode,             // next_action.pix_display_qr_code.data (copia-e-cola)
        string QrCodeImageUrl,     // next_action.pix_display_qr_code.image_url_png (ou svg)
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

    // DTO simplificado do evento Stripe, preenchido pelo StripeGateway
    // APÓS a assinatura ser validada. Não é bindado direto do body da request.
    public sealed record StripeWebhookPayload(
        string EventId,            // event.Id (evt_...)
        string Type,               // event.Type (ex: payment_intent.succeeded)
        string PaymentIntentId,    // event.Data.Object.Id (pi_...)
        string? OutTradeNo         // event.Data.Object.Metadata["out_trade_no"]
    );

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
        // Recebe também os dados do cliente (nome, e-mail, CPF), exigidos pela Stripe
        Task<GatewayResult> CreatePixPaymentAsync(
            Payment payment, CreatePaymentRequest request, CancellationToken ct);
    }

    public interface IStripeGateway : IPaymentGateway
    {
        // Recebe o body BRUTO e o header Stripe-Signature.
        // Valida a assinatura (EventUtility.ConstructEvent) e devolve o DTO simplificado.
        WebhookEventResult ParseWebhookEvent(string rawBody, string stripeSignatureHeader);
    }

### `PaymentService` (Application)

    public interface IPaymentService
    {
        Task<PaymentResult> CreateAsync(CreatePaymentRequest request, CancellationToken ct);
        Task<PaymentResult> GetByIdAsync(Guid id, CancellationToken ct);
        Task<PaymentResult> HandleWebhookAsync(string rawBody, string stripeSignatureHeader, CancellationToken ct);
    }

> `PaymentService` injeta `IStripeGateway` (que já herda `IPaymentGateway`) e `IPaymentRepository`.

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
            app.MapPost("/webhooks/stripe", HandleStripeWebhookAsync)
               .WithTags("Webhooks")
               .AllowAnonymous()
               .Produces(StatusCodes.Status200OK)
               .ProducesProblem(StatusCodes.Status400BadRequest)
               .ProducesProblem(StatusCodes.Status404NotFound);
            return app;
        }

        // IMPORTANTE: a assinatura é calculada sobre o body BRUTO.
        // Por isso o endpoint lê o body como string (NÃO bindar para um DTO).
        internal static async Task<IResult> HandleStripeWebhookAsync(
            HttpRequest request,
            IPaymentService service,
            CancellationToken ct)
        {
            using var reader = new StreamReader(request.Body);
            var rawBody = await reader.ReadToEndAsync(ct);
            var signature = request.Headers["Stripe-Signature"].ToString();

            var result = await service.HandleWebhookAsync(rawBody, signature, ct);
            /* switch no PaymentResult */
        }
    }

**Mapeamento union → IResult** (dentro do switch):
- `Created` → `Results.Created($"/payments/{r.Id}", r)`
- `Found` → `Results.Ok(r)`
- `Validation` → `Results.ValidationProblem(...)` (400)
- `NotFound` → `Results.Problem(..., statusCode: 404)`
- `Gateway` → `Results.Problem(..., statusCode: 502)`

## 8. Fluxo de pagamento

### Happy path — criação (Stripe Pix)
1. `POST /payments` recebe `CreatePaymentRequest`, Data Annotations validam.
2. `PaymentService.CreateAsync`:
   - Gera `OutTradeNo` (ex: `PAY-{Guid:N}`).
   - Cria `Payment` com `Status = Pending`, `Method = Pix`.
   - `IPaymentGateway.CreatePixPaymentAsync(payment, request, ct)` → `StripeGateway` (Stripe.net).
   - Se `GatewayResult.Success`: preenche `GatewayTransactionId` (= `PaymentIntent.Id`), `QrCode`, `QrCodeImageUrl`, `ExpiresAt`; persiste; retorna `Created`.
   - Se `GatewayResult.Failure`: persiste com `Status = Failed`; retorna `Gateway`.
3. Resposta 201 com `CreatePaymentResponse`.

**O que o `StripeGateway` faz na criação:**
- Cria um `PaymentIntent` com `amount` em **centavos** (`long`, ex: `(long)Math.Round(payment.Amount * 100)`), `currency: "brl"`, `payment_method_types: ["pix"]`.
- **`confirm: true`** com `payment_method_data.type = "pix"`: é a confirmação que gera o QR Code (`next_action`) e inicia o timer de expiração do Pix.
- Dados do cliente: nome e e-mail em `billing_details`. **CPF**: a análise sugeriu enviar via `tax_id`, mas o campo/local exato **precisa ser validado na doc da Stripe antes de implementar**.
- `metadata["out_trade_no"] = payment.OutTradeNo` (usado para correlacionar o webhook com o `Payment`).
- `IdempotencyKey = payment.OutTradeNo` nas opções da requisição (evita cobrança duplicada em retry).
- Expiração do Pix configurável em `payment_method_options.pix.expires_after_seconds` (default da Stripe: 86400s = 1 dia).
- Resposta: `next_action.pix_display_qr_code` traz `data` (copia-e-cola) → `QrCode`; `image_url_png`/`image_url_svg` → `QrCodeImageUrl`; `expires_at` → `ExpiresAt`; `PaymentIntent.Id` → `TransactionId`.
- PaymentIntent retornando `requires_action` (com o QR) = `Payment.Status = Pending` (o enum não tem `Processing`).

### Webhook — atualização de status
1. `POST /webhooks/stripe` recebe o evento bruto + header `Stripe-Signature`.
2. `PaymentService.HandleWebhookAsync(rawBody, signature)`:
   - `IStripeGateway.ParseWebhookEvent(rawBody, signature)` — valida via `EventUtility.ConstructEvent` + `StripeOptions.WebhookSecret`.
     - `Invalid` → `ValidationError` (400).
   - Busca `Payment` por `OutTradeNo` (vindo de `metadata.out_trade_no`).
     - Não encontrado → `NotFoundError` (404).
   - **Idempotência**: se `Payment.Status` já é final (`Paid`, `Expired`, `Failed`), retorna 200 sem alterar.
   - Mapeia `Type` → `PaymentStatus` e atualiza `UpdatedAt`:

     | `event.Type` | `PaymentStatus` |
     |---|---|
     | `payment_intent.succeeded` | `Paid` |
     | `payment_intent.payment_failed` | `Failed` |
     | `payment_intent.canceled` | `Failed` (alternativa: `Expired`, conforme regra de negócio) |
     | `payment_intent.processing` | `Pending` |
     | qualquer outro tipo (ex: `payment_intent.requires_action`) | ignorar: retorna 200 sem alterar (evita retry desnecessário da Stripe) |

   - `SaveChangesAsync`.
   - Retorna 200.

> Nota: segundo a doc da Stripe, um Pix expirado devolve o PaymentIntent ao estado `requires_payment_method`. Validar em teste qual evento chega nesse caso; por ora cai em `payment_failed` → `Failed`.

## 9. Configuração

### `StripeOptions`

    public sealed class StripeOptions
    {
        public const string SectionName = "Stripe";
        public string SecretKey { get; init; } = string.Empty;      // sk_test_...
        public string WebhookSecret { get; init; } = string.Empty;  // whsec_...
    }

### `.env.example`

    Stripe__SecretKey=
    Stripe__WebhookSecret=
    ConnectionStrings__Default=Host=localhost;Port=5432;Database=payments;Username=postgres;Password=postgres
    ASPNETCORE_ENVIRONMENT=Development

(Variáveis `Pagsmile__*` removidas.)

### User Secrets (dev)

    dotnet user-secrets init --project src/PaymentApi.Api
    dotnet user-secrets set "Stripe:SecretKey" "sk_test_..." --project src/PaymentApi.Api
    dotnet user-secrets set "Stripe:WebhookSecret" "whsec_..." --project src/PaymentApi.Api

### Webhook em dev/prod
- **Dev**: Stripe CLI (`stripe listen --forward-to http://localhost:<porta>/webhooks/stripe`); o `whsec_...` exibido pela CLI vai no `Stripe:WebhookSecret`.
- **Prod (Render)**: cadastrar a URL pública `/webhooks/stripe` no Dashboard da Stripe e usar o `whsec_...` desse endpoint.

## 10. Testes (NUnit + NSubstitute, AAA)

Nomenclatura: `Should_ExpectedBehavior_When_StateUnderTest`

### `PaymentServiceTests` (mock de `IStripeGateway` e `IPaymentRepository`)

| Teste | Cobre |
|---|---|
| `Should_CreatePaymentWithPendingStatus_When_GatewaySucceeds` | happy path criação |
| `Should_ReturnGatewayError_When_GatewayFails` | falha do gateway |
| `Should_PersistPaymentWithFailedStatus_When_GatewayFails` | persistência em falha |
| `Should_ReturnPayment_When_GetByIdWithExistingId` | leitura OK |
| `Should_ReturnNotFound_When_GetByIdWithUnknownId` | 404 |
| `Should_UpdateStatusToPaid_When_WebhookReportsSucceeded` | webhook feliz |
| `Should_ReturnValidationError_When_WebhookSignatureInvalid` | gateway devolve `Invalid` |
| `Should_ReturnNotFound_When_WebhookForUnknownOutTradeNo` | correlação |
| `Should_NotChangeStatus_When_WebhookReceivedForAlreadyFinalPayment` | idempotência |
| `Should_IgnoreEvent_When_WebhookTypeIsNotHandled` | tipos não tratados → 200 sem alterar |

> Testes de payload/HTTP do `CreatePixPaymentAsync` ficam fora do escopo: exigiriam mockar o transporte do SDK.

## 11. Decisões travadas (log)

- **Gateway: Stripe** (substitui Pagsmile). Pix via `PaymentIntent` com `payment_method_types: ['pix']`, usando o SDK oficial `Stripe.net` para criação e verificação de webhook.
- **Risco a confirmar**: Pix na Stripe é voltado a clientes no Brasil e depende da conta/Dashboard; confirmar que Pix está disponível na conta em modo teste antes de seguir para o passo 4.
- **Pix apenas, Boleto como futuro**: prazo curto; Boleto exige campos extras e fluxo de resposta diferente. Enum já contempla `Boleto`.
- **Webhook incluído**: requisito de "controle de estados" fica crível; a Stripe já suporta nativamente com retry.
- **Assinatura validada via SDK**: `EventUtility.ConstructEvent` + header `Stripe-Signature` + `WebhookSecret`. Sem SHA256 manual. Barato, conta ponto, evita webhook forjado.
- **Body bruto no webhook**: o endpoint lê a request como string; o endpoint não faz bind em DTO (a assinatura depende dos bytes originais).
- **SDK isolado na Infrastructure**: `Application` não referencia `Stripe.net`; o `StripeGateway` converte `Stripe.Event` → `StripeWebhookPayload`.
- **Correlação do webhook**: `metadata["out_trade_no"]` no `PaymentIntent` + busca por `OutTradeNo` (repositório inalterado).
- **Idempotência simples**: se `Status` já é final, webhook é no-op; eventos não tratados retornam 200. Sem tabela de eventos processados (overkill para MVP). Na criação, `IdempotencyKey = OutTradeNo`.
- **Mapeamento de eventos**: `succeeded` → `Paid`; `payment_failed` → `Failed`; `canceled` → `Failed`; `processing` → `Pending`.
- **Service Pattern sem repositório genérico**: `IPaymentRepository` fino (só métodos usados) para manter testabilidade com NSubstitute.
- **Union Types**: substitui Result pattern; a API serializa direto para JSON body (funciona para POST/GET com body; não funciona para route/query).
- **User Secrets + env vars**: mesmo binding, `Stripe:SecretKey` ↔ `Stripe__SecretKey`.
- **Migrations do EF Core**: context.Database.Migrate() será executado no startup do Program.cs para garantir que o schema do Render esteja sempre atualizado sem precisar de comandos manuais.
- **Commits semânticos em PT-BR**: tipo e escopo em inglês (padrão Conventional Commits), descrição em português.
- **`WebhookEventResult` inclui `NotFoundError`**: o webhook tem três desfechos (payload válido → 200, assinatura inválida → 400, `out_trade_no` inexistente → 404). Union de 3 casos.
- **Eventos desconhecidos do Stripe → 200 sem alterar**: `payment_intent.requires_action` e afins não mudam estado. Retornar 400 faria a Stripe retentar indefinidamente o mesmo evento.
- **`HandleWebhookAsync` retorna o `payload` original em sucesso**: o endpoint só precisa saber que o evento foi processado (200). O `Payment` já foi persistido dentro do serviço.
- **PublishableKey removida**: Não é usada pelo backend; removida do `StripeOptions` e dos User Secrets para manter o código limpo.
- **Testes do Gateway removidos**: Testar a integração HTTP do `StripeGateway` exigiria mocks complexos (ou WireMock), o que foge do escopo KISS. O foco dos testes ficou 100% na regra de negócio do `PaymentService`.

## 12. Checklist de Conclusão

**Concluído:**
- [x] `dotnet build` limpo (sem warnings relevantes)
- [x] Swagger acessível em `/swagger`
- [x] Endpoints de pagamento implementados (POST/GET com switch de union)
- [x] Endpoint de webhook com validação de assinatura (raw body + header)
- [x] Validação automática de Data Annotations via `AddValidation()`
- [x] Migration `InitialCreate` commitada no repositório
- [x] `Database.Migrate()` no startup
- [x] Pix habilitado e testado na conta Stripe (modo teste)
- [x] Webhook Stripe testado (Stripe CLI `stripe listen` ou teste unitário com assinatura gerada)
- [x] `dotnet test` verde
- [x] Dockerfile builda e roda
- [x] `.env.example` completo (variáveis `Stripe__*`, sem `Pagsmile__*`)

**Pendente:**
- [ ] README com todas as seções do edital
- [ ] Deploy no Render funcionando
- [ ] Commits em Conventional Commits (não squashar tudo em um)
- [ ] `docs/ARCHITECTURE.md` escrito (diagrama de camadas + fluxo)
- [ ] Seção "uso de IA" no README (se usar)

## 13. Próximos passos (ordem de execução)
1. Criar solution + projetos + referências (API e Tests criados; faltam os 3 Class Libraries) — **(Concluído)**
2. Domain (enums + `Payment`) — **(Concluído)**
3. Application (DTOs, interfaces, unions, errors, `PaymentService`) — **(Concluído)**
4. Infrastructure (DbContext, repository, `StripeGateway`, `StripeOptions`) — **(Concluído)**
5. Migration inicial (`dotnet ef migrations add InitialCreate`) + `Database.Migrate()` no `Program.cs` — **(Concluído)**
6. API (`Program.cs`, endpoints, DI, Swagger, Data Annotations) — **(Concluído)**
7. Testes (`PaymentServiceTests` primeiro) — **(Concluído)**
8. Dockerfile + `.env.example` — **(Concluído)**
9. README + `ARCHITECTURE.md` — **(Pendente)**
10. Deploy no Render — **(Em andamento)**
11. Revisão final + commits — **(Pendente)**