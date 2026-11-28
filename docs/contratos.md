# Contratos das APIs e mensagens

Este documento descreve os contratos HTTP de `Caixa.Api` e `Consolidado.Api`, além do evento usado para integrar a Caixa ao serviço de consolidação.

## Convenções

- As APIs recebem e retornam JSON com propriedades em `camelCase`.
- O evento RabbitMQ usa os nomes das propriedades .NET em `PascalCase`.
- Datas de operação usam `YYYY-MM-DD` (`DateOnly`).
- Instantes usam timestamps ISO 8601 com offset, por exemplo `2026-11-26T14:30:00+00:00`.
- Valores monetários são números decimais positivos, com no máximo duas casas decimais.
- `type` aceita os valores `"Credit"` e `"Debit"`.
- Erros de validação retornam `400 Bad Request` no formato `ValidationProblemDetails`.
- As APIs não exigem autenticação nesta versão.

As APIs estão disponíveis localmente em `http://localhost:8080` (Caixa) e `http://localhost:8081` (Consolidado). Swagger UI está disponível em `/swagger` e o documento OpenAPI em `/openapi/v1.json` em cada API.

## Caixa API

### Registrar nova transação do POS

`POST /api/entries`

Cria uma nova transação imutável. A API gera um GUID, que é o identificador único do lançamento, e o retorna no campo `id`. Esse mesmo `id` é usado nas rotas `GET`; não existe um campo separado `saleOrderId`.

Corpo da requisição:

```json
{
  "type": "Credit",
  "amount": 125.50,
  "entryDate": "2026-11-26",
  "description": "Venda balcão"
}
```

Regras do corpo:

| Campo | Tipo | Regra |
|---|---|---|
| `type` | string | `"Credit"` ou `"Debit"` |
| `amount` | decimal | Maior que zero, até `9999999999999999.99` e com no máximo duas casas decimais |
| `entryDate` | string `YYYY-MM-DD` | Data obrigatória do lançamento |
| `description` | string | Obrigatória; de 1 a 250 caracteres após remoção de espaços externos |

| Status | Significado |
|---|---|
| `201 Created` | Transação criada; o header `Location` aponta para a consulta pelo GUID. |
| `400 Bad Request` | Corpo ou dados de domínio inválidos. |

Cada POST cria um lançamento com um novo GUID e não é idempotente. Se a resposta do POST for perdida, uma nova chamada pode criar outro lançamento. Lançamentos não podem ser alterados nem excluídos; correções devem ser registradas como novos lançamentos compensatórios.

Exemplo de resposta `201`:

```json
{
  "id": "c573bf64-9e83-4f12-a815-25281536dbf2",
  "type": "Credit",
  "amount": 125.50,
  "entryDate": "2026-11-26",
  "description": "Venda balcão",
  "createdAt": "2026-11-26T14:30:00+00:00"
}
```

### Consultar lançamento por GUID

`GET /api/entries/{id}`

`id` deve ser um UUID. Retorna `200 OK` com o lançamento ou `404 Not Found` quando o GUID não existir.

### Listar lançamentos por data

`GET /api/entries?date=2026-11-26`

Retorna `200 OK` com uma lista de lançamentos daquela data. Quando não houver lançamentos, retorna uma lista vazia.

## Consolidado API

### Consultar relatório diário

`GET /api/reports/daily/{date}`

`date` usa `YYYY-MM-DD`. Retorna `200 OK` com o relatório ou `404 Not Found` enquanto ainda não existir consolidação para a data.

### Consultar relatórios por período

`GET /api/reports/daily?from=2026-11-01&to=2026-11-26`

As datas inicial e final são inclusivas e o intervalo pode conter no máximo 31 dias. Retorna `200 OK` com uma lista ordenada por data, contendo somente os dias que possuem consolidação. Datas invertidas ou períodos maiores retornam `400 Bad Request` com o campo inválido em `errors`.

Contrato de cada relatório:

```json
{
  "date": "2026-11-26",
  "credits": 125.50,
  "debits": 35.25,
  "balance": 90.25,
  "entryCount": 2,
  "updatedAt": "2026-11-26T14:35:00+00:00"
}
```

`balance` é calculado como créditos menos débitos. O relatório é uma projeção eventual: após criar um lançamento, pode haver atraso até o Worker processar a mensagem.

## Health checks

As duas APIs expõem:

- `GET /health/live`: indica que o processo está ativo.
- `GET /health/ready`: verifica a conexão com o PostgreSQL usado pela API.

Uma resposta pronta tem o formato `{"status":"ready"}`. O Worker não expõe endpoints HTTP.

## Mensagem `CashEntryCreated`

Quando um novo lançamento é criado, `Caixa.Api` grava o evento na outbox na mesma transação PostgreSQL do lançamento. O `OutboxPublisher` publica o evento no RabbitMQ.

Topologia:

| Elemento | Nome / valor |
|---|---|
| Exchange | `cash.entries` (direct, durable) |
| Routing key | `cash.entry.created` |
| Fila do Worker | `daily-consolidation.entries` (durable) |
| Dead-letter exchange | `cash.entries.dead` |
| Dead-letter queue | `daily-consolidation.entries.dead` |
| Content type | `application/json` |
| Entrega | Persistente; consumidor usa confirmação manual |

Payload:

```json
{
  "MessageId": "c573bf64-9e83-4f12-a815-25281536dbf2",
  "EntryId": "c573bf64-9e83-4f12-a815-25281536dbf2",
  "Type": "Credit",
  "Amount": 125.50,
  "EntryDate": "2026-11-26",
  "Description": "Venda balcão",
  "CreatedAt": "2026-11-26T14:30:00+00:00"
}
```

| Campo | Tipo | Significado |
|---|---|---|
| `MessageId` | UUID | Identificador estável usado para deduplicação. Atualmente é igual ao `EntryId` e ao header `MessageId` do RabbitMQ. |
| `EntryId` | UUID | Identificador do lançamento de Caixa que originou o evento. |
| `Type` | string | `"Credit"` ou `"Debit"`. |
| `Amount` | decimal | Valor do lançamento. |
| `EntryDate` | string `YYYY-MM-DD` | Data operacional do lançamento. |
| `Description` | string | Descrição informada no lançamento. |
| `CreatedAt` | timestamp ISO 8601 | Instante em que o lançamento foi registrado. |

O Worker valida os campos necessários, registra o `messageId` processado e atualiza o agregado diário na mesma transação do banco `consolidado`. Uma mensagem repetida não altera os totais novamente. Mensagens inválidas são encaminhadas à dead-letter queue; falhas transitórias de processamento são reprocessadas.
