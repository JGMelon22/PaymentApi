# Payment API

API REST para **criação e acompanhamento de cobranças Pix** com integração à **Stripe** (modo teste), construída com **.NET 11**, **Minimal APIs** e **PostgreSQL**.

- **API hospedada:** https://paymentapi-efx3.onrender.com
- **Swagger UI:** https://paymentapi-efx3.onrender.com/swagger

> Se o serviço estiver em repouso no Render, a primeira requisição pode levar alguns segundos (cold start).

---

## Sobre o projeto

**Descrição:** serviço de pagamentos que gera uma cobrança Pix (QR Code + código copia-e-cola), persiste a transação e mantém o status atualizado a partir dos webhooks da Stripe.

**Objetivo:** desafio técnico para Desenvolvedor Back-end Júnior (Juntos Se Faz). O foco é uma solução simples, funcional, segura e bem documentada, com escopo enxuto por decisão de projeto.

**O que a API faz:**

- Cria cobrança Pix via Stripe e persiste o pagamento no PostgreSQL;
- Consulta pagamento por `id`;
- Recebe webhooks da Stripe, valida a assinatura e atualiza o status;
- Trata retries de webhook de forma idempotente;
- Trata falhas do gateway sem perder rastreabilidade.

---

## Integração escolhida e fluxo de pagamentos

**Integração:** [Stripe](https://stripe.com/) (Pix, ambiente de testes), via SDK oficial `Stripe.net`.
A Stripe foi utilizada em alinhamento com a equipe avaliadora.

### Criação da cobrança

```
Cliente → POST /payments → PaymentService → StripeGateway → Stripe (PaymentIntent Pix)
                               ↓
              Payment (Pending) + QR Code persistidos
                               ↓
        201 Created { id, outTradeNo, status, qrCode, qrCodeImageUrl, expiresAt }
```

- Cada pagamento recebe um `OutTradeNo` próprio (`PAY-...`), usado também como **chave de idempotência** na chamada à Stripe.
- Se a Stripe falhar, o `Payment` é salvo com status `Failed` e a API responde `502`.

### Atualização de status via webhook

```
Stripe → POST /webhooks/stripe (corpo bruto + header Stripe-Signature)
            ↓
   StripeGateway valida a assinatura (EventUtility.ConstructEvent)
            ↓
   PaymentService busca o pagamento por OutTradeNo,
   aplica idempotência, atualiza o status e persiste
            ↓
   200 OK
```

| Evento Stripe | Status resultante |
|---|---|
| `payment_intent.succeeded` | `Paid` |
| `payment_intent.payment_failed` | `Failed` |
| `payment_intent.canceled` | `Failed` |
| `payment_intent.processing` | `Pending` |
| demais eventos | ignorados (`200`, sem alteração) |

Status possíveis: `Pending`, `Paid`, `Failed`, `Expired`.

---

## Tecnologias e arquitetura

| Camada | Escolha |
|---|---|
| Runtime / API | .NET 11, Minimal APIs |
| Banco / ORM | PostgreSQL, EF Core (Npgsql) |
| Gateway | Stripe (`Stripe.net`) |
| Validação | Data Annotations |
| Erros esperados | Union Types (sem `null` nem exceptions para fluxo normal) |
| Documentação | Swagger / OpenAPI |
| Testes | NUnit + NSubstitute |
| Container / Deploy | Docker multi-stage, Render |

**Arquitetura em camadas com Service Pattern** (sem MediatR/CQRS, por ser um escopo pequeno):

```
PaymentApi.Api            → endpoints, DI, Swagger
PaymentApi.Application    → PaymentService, DTOs, unions, contratos
PaymentApi.Domain         → Payment e enums (sem dependências)
PaymentApi.Infrastructure → EF Core (repositório) e StripeGateway
PaymentApi.Tests          → testes unitários do PaymentService
```

A `Application` não conhece o `Stripe.net`: o SDK fica isolado na `Infrastructure`, o que permite testar a regra de negócio apenas com mocks. Diagramas e decisões detalhadas em [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md).

---

## Como executar localmente

### Pré-requisitos

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/) (para o PostgreSQL local) ou um Postgres acessível
- Conta na Stripe com **Pix habilitado em modo teste**
- [Stripe CLI](https://stripe.com/docs/stripe-cli) (para receber webhooks localmente)

### 1. Clonar e restaurar

```bash
git clone <url-do-repo>
cd PaymentApi
dotnet restore
```

### 2. Banco de dados

```bash
docker run --name payments-db -e POSTGRES_PASSWORD=postgres \
  -e POSTGRES_DB=payments -p 5432:5432 -d postgres:16
```

As **migrations são aplicadas automaticamente** na inicialização (`Database.Migrate()`), sem passo manual.

### 3. Variáveis de ambiente

Modelo em [`.env.example`](.env.example):

```env
Stripe__SecretKey=sk_test_...
Stripe__WebhookSecret=whsec_...
ConnectionStrings__Default=Host=localhost;Port=5432;Database=payments;Username=postgres;Password=postgres
ASPNETCORE_ENVIRONMENT=Development
```

| Variável | Descrição |
|---|---|
| `Stripe__SecretKey` | Chave secreta de teste da Stripe (`sk_test_...`) |
| `Stripe__WebhookSecret` | Segredo de assinatura do webhook (`whsec_...`) |
| `ConnectionStrings__Default` | String de conexão do PostgreSQL |
| `ASPNETCORE_ENVIRONMENT` | `Development` ou `Production` |

O .NET **não lê arquivos `.env` automaticamente**. Em desenvolvimento, o caminho recomendado é o **User Secrets** (nada de segredo no repositório):

```bash
dotnet user-secrets init --project src/PaymentApi.Api
dotnet user-secrets set "Stripe:SecretKey"     "sk_test_..." --project src/PaymentApi.Api
dotnet user-secrets set "Stripe:WebhookSecret" "whsec_..."   --project src/PaymentApi.Api
dotnet user-secrets set "ConnectionStrings:Default" \
  "Host=localhost;Port=5432;Database=payments;Username=postgres;Password=postgres" \
  --project src/PaymentApi.Api
```

Em produção/Docker, use variáveis de ambiente (`Stripe__SecretKey` equivale a `Stripe:SecretKey`).

### 4. Rodar

```bash
dotnet run --project src/PaymentApi.Api
```

A API sobe em `http://localhost:5000` (ou na porta definida em `launchSettings.json`).

### Com Docker

```bash
docker build -t payment-api .
docker run --rm -p 8080:8080 --env-file .env payment-api
```

Para acessar um Postgres rodando na máquina host, use `Host=host.docker.internal` na connection string (no Linux, adicione `--add-host=host.docker.internal:host-gateway`).

---

## Swagger e como testar a API

- **Local:** `http://localhost:5000/swagger`
- **Hospedado:** https://paymentapi-efx3.onrender.com/swagger

O Swagger documenta todos os endpoints, schemas, exemplos de requisição/resposta e códigos HTTP, e permite executar as chamadas pelo botão **Try it out**.

### Passo a passo

1. **Criar a cobrança:** `POST /payments` → copie o `id` retornado.
2. **Consultar:** `GET /payments/{id}` → status inicial `Pending`.
3. **Receber webhooks localmente:** em outro terminal, rode
   ```bash
   stripe listen --forward-to http://localhost:5000/webhooks/stripe
   ```
   e coloque o `whsec_...` exibido no segredo `Stripe:WebhookSecret`.
4. **Simular o pagamento:** em modo teste, a Stripe oferece uma página de teste do Pix com o botão **Simulate scan**, onde é possível autorizar ou expirar o pagamento. A URL dela é o `hosted_instructions_url` do PaymentIntent (visível no Dashboard da Stripe, em Developers → Logs, na resposta de `POST /v1/payment_intents`).
5. **Conferir:** o webhook chega, e `GET /payments/{id}` passa a retornar `Paid`.

### Exemplo com cURL

```bash
curl -X POST https://paymentapi-efx3.onrender.com/payments \
  -H "Content-Type: application/json" \
  -d '{
    "amount": 50.00,
    "customerName": "Maria Souza",
    "customerEmail": "maria@example.com",
    "customerDocument": "12345678901"
  }'
```

---

## Endpoints

Detalhes completos (schemas e exemplos) no Swagger.

| Método | Rota | Descrição | Respostas |
|---|---|---|---|
| `POST` | `/payments` | Cria cobrança Pix | `201`, `400` (validação), `502` (falha na Stripe) |
| `GET` | `/payments/{id}` | Consulta pagamento | `200`, `404` |
| `POST` | `/webhooks/stripe` | Recebe eventos da Stripe | `200`, `400` (assinatura inválida), `404` (pagamento não encontrado) |

**Exemplo de resposta de `POST /payments` (`201 Created`):**

```json
{
  "id": "8f1c...-...",
  "outTradeNo": "PAY-8f1c...",
  "status": 0,
  "qrCode": "00020126...",
  "qrCodeImageUrl": "https://.../qr.png",
  "expiresAt": "2026-12-05T00:00:00Z"
}
```

`status: 0` corresponde a `Pending`.

---

## Segurança e validação

- **Credenciais fora do repositório:** User Secrets em desenvolvimento e variáveis de ambiente em produção; apenas `.env.example` (sem segredos) é versionado.
- **Webhook autenticado:** a assinatura (`Stripe-Signature`) é validada com o SDK sobre o **corpo bruto** da requisição; requisições forjadas recebem `400`.
- **Idempotência:** na criação (chave de idempotência na Stripe) e no webhook (pagamento em status final não é alterado novamente).
- **Validação de entrada (Data Annotations):**
  - `amount` entre R$ 1,00 e R$ 100.000,00;
  - `customerName` com até 120 caracteres;
  - `customerEmail` em formato válido;
  - `customerDocument` com 11 a 14 dígitos;
  - `description` com até 200 caracteres.
- **Erros esperados sem exceptions:** validação, não encontrado e falha de gateway são modelados com Union Types e mapeados para os status HTTP corretos.

---

## Testes

```bash
dotnet test
```

Os testes cobrem o `PaymentService` (regra de negócio), com `IStripeGateway` e `IPaymentRepository` mockados via NSubstitute, no padrão AAA e com nomes `Should_ExpectedBehavior_When_StateUnderTest`.

**Cenários cobertos:**

- criação com sucesso (`Pending` + persistência);
- falha do gateway (retorno `502` + persistência com `Failed`);
- consulta existente e inexistente (`404`);
- webhook `succeeded` atualizando para `Paid`;
- assinatura inválida (`400`);
- `out_trade_no` desconhecido (`404`);
- idempotência em status final;
- tipos de evento não tratados (`200` sem alterar).

A chamada HTTP real ao `StripeGateway` não tem teste automatizado (exigiria WireMock ou mock do transporte do SDK); ela foi validada manualmente em modo teste da Stripe.

---

## Uso de inteligência artificial

**Ferramentas:** DeepSeek, Claude e ChatGPT.

| Etapa | Uso | Finalidade |
|---|---|---|
| Planejamento | Discussão de decisões técnicas | Comparar stack, padrões e trade-offs |
| Desenvolvimento | Revisão de código e sugestões de refactor | Melhorar organização e legibilidade |
| Testes | Apoio na escrita dos testes unitários | Cobrir cenários de sucesso e de erro |
| Documentação | Redação e revisão do README e do `ARCHITECTURE.md` | Clareza e padronização |

**Como o código foi revisado, validado e testado:**

- toda sugestão da IA foi lida, entendida e ajustada antes de entrar no projeto; as decisões de arquitetura e a modelagem de domínio foram minhas;
- testes unitários executados com `dotnet test`;
- testes manuais ponta a ponta no Swagger, com a Stripe CLI (`stripe listen`) em modo teste;
- validação final no ambiente hospedado, com o webhook cadastrado no Dashboard da Stripe.

---

## Deploy

Hospedado no **Render**:

- Web Service (Docker): https://paymentapi-efx3.onrender.com
- PostgreSQL gerenciado, com `ConnectionStrings__Default` configurada no serviço;
- migrations automáticas na inicialização;
- webhook cadastrado na Stripe apontando para `https://paymentapi-efx3.onrender.com/webhooks/stripe`.

---

## Limitações e próximos passos

Fora do escopo desta entrega, por prazo:

- autenticação e autorização (hoje os endpoints são públicos);
- histórico de transações com filtros;
- boleto e cartão de crédito (o enum `PaymentMethod.Boleto` já existe);
- deduplicação de webhooks por `event.id` (hoje a idempotência é por status final);
- logs estruturados e métricas (OpenTelemetry).

---

## Estrutura do projeto

```
PaymentApi/
├── src/
│   ├── PaymentApi.Api/
│   ├── PaymentApi.Application/
│   ├── PaymentApi.Domain/
│   └── PaymentApi.Infrastructure/
├── tests/
│   └── PaymentApi.Tests/
├── docs/
│   ├── ARCHITECTURE.md
│   └── CONTEXT.md
├── .env.example
├── Dockerfile
├── PaymentApi.slnx
└── README.md
```
