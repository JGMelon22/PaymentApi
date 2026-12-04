# ARCHITECTURE — Payment API

## Camadas

```mermaid
graph TD
    Api[PaymentApi.Api<br/>Endpoints / DI / Swagger] --> App[PaymentApi.Application<br/>PaymentService / DTOs / Unions]
    App --> Domain[PaymentApi.Domain<br/>Payment / Enums]
    App --> Infra[PaymentApi.Infrastructure<br/>EF Core / StripeGateway]
    Infra --> DB[(PostgreSQL)]
    Infra --> Stripe((Stripe API))
```

- `Domain` não depende de nada.
- `Application` depende só de `Domain` e **não conhece `Stripe.net`**.
- `Infrastructure` implementa os contratos de `Application`.
- `Api` orquestra tudo via DI.

## Fluxo de criação

```mermaid
sequenceDiagram
    participant C as Cliente
    participant API as Endpoint
    participant S as PaymentService
    participant G as StripeGateway
    participant DB as PostgreSQL
    C->>API: POST /payments
    API->>S: CreateAsync
    S->>G: CreatePixPaymentAsync
    G-->>S: GatewayPayment (qr, txId, expira)
    S->>DB: INSERT Payment(Pending)
    API-->>C: 201 Created
```

## Fluxo de webhook

```mermaid
sequenceDiagram
    participant St as Stripe
    participant API as Endpoint
    participant S as PaymentService
    participant G as StripeGateway
    participant DB as PostgreSQL
    St->>API: POST /webhooks/stripe (raw + signature)
    API->>S: HandleWebhookAsync
    S->>G: ParseWebhookEvent
    G-->>S: payload válido
    S->>DB: UPDATE Payment (idempotência por status final)
    API-->>St: 200 OK
```

## Decisões principais

| Decisão | Justificativa |
|---|---|
| Service Pattern sem MediatR | Escopo pequeno; evitar overengineering |
| Union Types para erros esperados | Compilador força tratamento de todos os casos |
| SDK Stripe isolado em Infrastructure | Application testável com NSubstitute |
| Webhook com body bruto | Necessário para validar `Stripe-Signature` |
| Idempotência por status final | Simples e suficiente; sem tabela de eventos |
| `Database.Migrate()` no startup | Deploy no Render sem passo manual |