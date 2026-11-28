# Bancos de dados: MER e dicionário de dados

Este documento descreve o modelo físico dos bancos PostgreSQL do sistema. Existem dois bancos independentes: `caixa`, mantido pela `Caixa.Api`, e `consolidado`, atualizado pelo `consolidado.Worker` e consultado pela `Consolidado.Api`.

As tabelas descritas são criadas pela inicialização da aplicação em [`CashflowDatabase`](../src/Caixa.Infrastructure/CashflowDatabase.cs), no `search_path` da conexão (no Compose, o schema PostgreSQL padrão `public`). A configuração local de hosts, portas e credenciais está em [Clonar e iniciar localmente](../README.md#clonar-e-iniciar-localmente).

## Banco `caixa`

Armazena o livro imutável de lançamentos e a outbox transacional usada para publicar eventos. O diagrama representa as tabelas físicas; não existe chave estrangeira entre elas.

```mermaid
erDiagram
    CASH_ENTRIES {
        uuid entry_id PK
        varchar_10 entry_type
        numeric_18_2 amount
        date entry_date
        varchar_250 description
        timestamptz created_at
    }
    OUTBOX_MESSAGES {
        uuid message_id PK
        varchar_100 event_type
        jsonb payload
        timestamptz created_at
        timestamptz published_at
    }
```

### Tabela `cash_entries`

| Coluna | Tipo PostgreSQL | Nulo | Chave | Descrição e regras |
|---|---|---:|---|---|
| `entry_id` | `UUID` | Não | PK | GUID gerado pela API; é o `id` retornado e usado nas consultas. |
| `entry_type` | `VARCHAR(10)` | Não | — | Tipo do lançamento: `Credit` ou `Debit`. Restrição `CHECK` limita os valores a esses dois. |
| `amount` | `NUMERIC(18,2)` | Não | — | Valor monetário positivo. Há `CHECK (amount > 0)`; a precisão limita o máximo armazenável a `9999999999999999.99`. |
| `entry_date` | `DATE` | Não | — | Data operacional do lançamento, sem horário. |
| `description` | `VARCHAR(250)` | Não | — | Descrição com até 250 caracteres. A API remove espaços externos e rejeita conteúdo vazio; o banco não possui `CHECK` para string vazia. |
| `created_at` | `TIMESTAMPTZ` | Não | — | Instante em que o lançamento foi registrado, fornecido pela aplicação em UTC. |

Todas as colunas são obrigatórias e não possuem valor `DEFAULT`. A chave primária também cria o índice único de `entry_id`.

**Índice secundário**

| Índice | Colunas / predicado | Finalidade |
|---|---|---|
| `ix_cash_entries_entry_date` | `(entry_date, created_at)` | Localizar lançamentos por data e ordená-los por instante de criação. |

### Tabela `outbox_messages`

Registra o evento na mesma transação PostgreSQL do lançamento. O publicador lê eventos pendentes, envia-os ao RabbitMQ e preenche `published_at` após a confirmação do broker.

| Coluna | Tipo PostgreSQL | Nulo | Chave | Descrição e regras |
|---|---|---:|---|---|
| `message_id` | `UUID` | Não | PK | Identificador da mensagem. Atualmente é igual a `cash_entries.entry_id` e ao `EntryId` do evento. |
| `event_type` | `VARCHAR(100)` | Não | — | Tipo de evento; atualmente `CashEntryCreated`. |
| `payload` | `JSONB` | Não | — | Corpo serializado do evento `CashEntryCreated`; o formato está detalhado em [Contratos das APIs e mensagens](contratos.md#mensagem-cashentrycreated). |
| `created_at` | `TIMESTAMPTZ` | Não | — | Instante associado à criação do evento, em UTC. |
| `published_at` | `TIMESTAMPTZ` | Sim | — | Nulo enquanto aguarda publicação; preenchido após publicação confirmada. |

Todas as colunas, exceto `published_at`, são obrigatórias e não possuem `DEFAULT`. O esquema não declara uma chave estrangeira entre `message_id` e `cash_entries.entry_id`: a associação é lógica, baseada no GUID compartilhado, e a gravação conjunta é garantida pela transação da API.

**Índice secundário**

| Índice | Colunas / predicado | Finalidade |
|---|---|---|
| `ix_outbox_messages_unpublished` | `(created_at) WHERE published_at IS NULL` | Encontrar e ordenar mensagens ainda não publicadas. É um índice parcial. |

## Banco `consolidado`

Armazena a projeção agregada por dia e os identificadores de eventos já processados. Não contém cópia relacional dos lançamentos; a atualização chega pelo evento RabbitMQ.

```mermaid
erDiagram
    DAILY_CONSOLIDATIONS {
        date entry_date PK
        numeric_18_2 credit_total
        numeric_18_2 debit_total
        numeric_18_2 balance
        bigint entry_count
        timestamptz updated_at
    }
    PROCESSED_MESSAGES {
        uuid message_id PK
        timestamptz processed_at
    }
```

### Tabela `daily_consolidations`

Mantém uma única linha por data. O Worker agrega cada evento aceito em uma transação que inclui o registro de deduplicação.

| Coluna | Tipo PostgreSQL | Nulo | Chave | Descrição e regras |
|---|---|---:|---|---|
| `entry_date` | `DATE` | Não | PK | Data operacional do agregado; garante no máximo uma consolidação por dia. |
| `credit_total` | `NUMERIC(18,2)` | Não | — | Soma dos lançamentos de crédito do dia. |
| `debit_total` | `NUMERIC(18,2)` | Não | — | Soma dos lançamentos de débito do dia. |
| `balance` | `NUMERIC(18,2)` | Não | — | Saldo acumulado, calculado como créditos menos débitos. Pode ser negativo. |
| `entry_count` | `BIGINT` | Não | — | Quantidade de eventos aplicados ao agregado. |
| `updated_at` | `TIMESTAMPTZ` | Não | — | Instante UTC da última atualização do dia. |

Todas as colunas são obrigatórias e não possuem `DEFAULT`. O banco não declara restrições `CHECK` para os totais ou a contagem; as regras de tipo e valor são validadas pelo Worker antes da gravação. A chave primária em `entry_date` também cria o índice usado nas consultas por dia e período.

### Tabela `processed_messages`

Usada para tornar o consumo idempotente. Cada mensagem aceita é registrada antes de atualizar o total diário, na mesma transação.

| Coluna | Tipo PostgreSQL | Nulo | Chave | Descrição e regras |
|---|---|---:|---|---|
| `message_id` | `UUID` | Não | PK | GUID estável do evento; repetição do mesmo GUID não incrementa novamente o consolidado. |
| `processed_at` | `TIMESTAMPTZ` | Não | — | Instante UTC em que o Worker registrou o evento. |

As duas colunas são obrigatórias e não possuem `DEFAULT`. A chave primária cria o índice único de `message_id`.

## Relação lógica entre os bancos

Não há chaves estrangeiras entre `caixa` e `consolidado`, nem acesso do Worker ao banco `caixa`. A integração é assíncrona:

1. `Caixa.Api` grava `cash_entries` e `outbox_messages` na mesma transação.
2. O publicador envia o payload ao RabbitMQ.
3. O Worker registra `MessageId` em `processed_messages` e atualiza `daily_consolidations`.
4. `Consolidado.Api` consulta somente `daily_consolidations`.

`outbox_messages.message_id` e `processed_messages.message_id` podem conter o mesmo GUID do evento, mas estão em bancos distintos e essa correspondência não é imposta por constraint relacional. Consulte a [arquitetura](arquitetura.md) e os [contratos](contratos.md) para o fluxo e o formato do evento.

## Inicialização e manutenção

- As aplicações criam tabelas e índices no startup com comandos idempotentes (`CREATE ... IF NOT EXISTS`).
- O schema atual não usa migrations versionadas nem carrega dados de exemplo.
- A inicialização da Caixa também remove estruturas legadas específicas (`cash_entries.idempotency_key` e o índice `ux_cash_entries_sale_order_id`). Mudanças futuras devem ser planejadas como migrations versionadas, especialmente em ambientes com dados.
- No Compose, os bancos usam volumes persistentes separados. Parar os containers não apaga os dados; remover os volumes apaga o conteúdo.
