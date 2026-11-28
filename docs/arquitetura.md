# Arquitetura e responsabilidades

## Visão geral

Três serviços de back-end com responsabilidades separadas, uma interface web Blazor e integração assíncrona orientada a eventos. Bancos PostgreSQL separados armazenam o livro de lançamentos e a projeção diária; RabbitMQ desacopla a gravação do processamento do consolidado.

```mermaid
flowchart LR
    Cliente[Cliente / operador]
    Web[Caixa.Web<br/>interface Blazor]
    Caixa[Caixa.Api<br/>escrita e consulta de lançamentos]
    Outbox[(Outbox transacional)]
    Broker[(RabbitMQ<br/>cash.entries)]
    Worker[consolidado.Worker<br/>consumidor e agregador]
    Report[Consolidado.Api<br/>consultas de relatório]
    CaixaDB[(PostgreSQL Caixa<br/>cash_entries, outbox_messages)]
    ConsolidadoDB[(PostgreSQL Consolidado<br/>daily_consolidations, processed_messages)]

    Cliente --> Web
    Web -->|POST /api/entries e GET lançamentos| Caixa
    Web -->|GET relatórios| Report
    Cliente -->|Integrações HTTP| Caixa
    Cliente -->|Integrações HTTP| Report
    Caixa --> CaixaDB
    Caixa --> Outbox
    Outbox -->|CashEntryCreated| Broker
    Broker --> Worker
    Worker --> ConsolidadoDB
    Report -->|somente leitura| ConsolidadoDB
    Caixa -->|consulta de lançamentos| CaixaDB
```

## Componentes e responsabilidades

| Componente | Responsabilidades | Interfaces |
|---|---|---|
| `Caixa.Web` | Interface interativa para registrar lançamentos e consultar movimentações e consolidações | Aplicação Blazor em `http://localhost:8082` |
| `Caixa.Api` | Registrar transações imutáveis do POS com GUID gerado pela API, consultar lançamentos, gravar outbox e publicar eventos | `POST /api/entries`, `GET /api/entries/{id}`, `GET /api/entries?date=...` |
| RabbitMQ | Entrega durável de `CashEntryCreated`; fila durável e dead-letter queue para eventos inválidos | Exchange `cash.entries`, routing key `cash.entry.created` |
| `consolidado.Worker` | Consumir evento, validar, deduplicar e atualizar agregados por data | Serviço background sem API pública |
| `Consolidado.Api` | Consultar projeção consolidada, sem atualizar dados | `GET /api/reports/daily/{date}`, `GET /api/reports/daily?from=...&to=...` |
| PostgreSQL Caixa | Livro de lançamentos e outbox transacional | Banco `caixa` |
| PostgreSQL Consolidado | Consolidações diárias e deduplicação de eventos | Banco `consolidado` |
| `Caixa.Core` | Regras de domínio e contrato de evento independentes de infraestrutura | Biblioteca compartilhada |
| `Caixa.Infrastructure` | Inicialização do esquema SQL utilizado pelos executáveis | Biblioteca compartilhada |

## Diagramas C4

### Nível 1 — Contexto do sistema
![Contexto de Sistema](imagens/System.svg)

### Nível 2 — Containers

### Caixa
![Conteiner Caixa](imagens/Conteiner-Caixa.svg)

---

### Consolidado
![Conteiner Caixa](imagens/Conteiner-Consolidado.svg)


## Fluxo de inserção do registro 

```mermaid
sequenceDiagram
    actor Operador
    participant Web as Caixa.Web
    participant API as Caixa.Api
    participant CaixaDB as PostgreSQL Caixa
    participant MQ as RabbitMQ

    Operador->>Web: Preenche e envia lançamento
    Web->>API: POST /api/entries
    API->>CaixaDB: BEGIN
    API->>CaixaDB: INSERT cash_entries
    API->>CaixaDB: INSERT outbox_messages
    API->>CaixaDB: COMMIT
    API-->>Web: 201 Created (GUID gerado)
    Web-->>Operador: Confirmação e GUID
    API->>CaixaDB: seleciona outbox pendente
    API->>MQ: publica mensagem persistente e aguarda confirmação
    API->>CaixaDB: marca outbox publicada
```
---

## Fluxo de atualização da consolidação

```mermaid
sequenceDiagram
    
    participant MQ as RabbitMQ
    participant Worker as consolidado.Worker
    participant ConsolidadoDB as PostgreSQL Consolidado
    actor Operador
    participant Web as Caixa.Web
    participant Report as Consolidado.Api

    MQ->>Worker: entrega CashEntryCreated
    Worker->>ConsolidadoDB: BEGIN, deduplica MessageId
    Worker->>ConsolidadoDB: atualiza daily_consolidations
    Worker->>ConsolidadoDB: COMMIT
    Worker-->>MQ: ACK
    Operador->>Web: Consulta relatório
    Web->>Report: GET /api/reports/daily?from=...&to=...
    Report->>ConsolidadoDB: lê daily_consolidations
    Report-->>Web: créditos, débitos, saldo e quantidade
    Web-->>Operador: Exibe consolidação
```

## Consistência e falhas

- A outbox evita perder a intenção de publicar quando o banco confirmou o lançamento, mas o broker está indisponível.
- A publicação usa mensagens persistentes e publisher confirms. Uma falha entre a confirmação do broker e a atualização da outbox pode gerar reentrega; `processed_messages` torna o consumidor idempotente.
- O Worker confirma a mensagem somente depois de persistir deduplicação e agregado na mesma transação PostgreSQL.
- Eventos que não podem ser desserializados vão para `daily-consolidation.entries.dead`. Falhas transitórias de processamento são rejeitadas com requeue.
- O relatório é eventualmente consistente. Lançamento recém-criado pode aparecer na consulta de lançamentos antes de aparecer no consolidado.

## Dados e propriedade lógica

- `cash_entries` e `outbox_messages`: escrita pela `Caixa.Api`.
- `processed_messages` e `daily_consolidations`: escrita pelo Worker; `Consolidado.Api` consulta a projeção.
- O Docker Compose mantém bancos PostgreSQL separados em containers e volumes distintos: `Caixa.Api` usa o banco `caixa`, e o Worker e `Consolidado.Api` usam o banco `consolidado`. O Worker recebe eventos pelo RabbitMQ, sem acesso ao banco de Caixa.
- O esquema é inicializado idempotentemente no startup. Uma implantação produtiva deve migrar para migrations versionadas e estratégia de compatibilidade de esquema.
- O MER físico, o dicionário de dados, as constraints e os índices estão documentados em [Bancos de dados: MER e dicionário de dados](banco-de-dados.md).

## Execução e interfaces

Docker Compose sobe a interface Blazor (`8082`), Caixa API (`8080`), API de relatórios (`8081`), Worker, RabbitMQ (`5672`, painel `15672`), PostgreSQL de Caixa (`5432`) e PostgreSQL de Consolidado (`5433`). Cada API fornece OpenAPI em `/openapi/v1.json` e health endpoints `/health/live` e `/health/ready`.

## Segurança e operação

A configuração local não habilita autenticação ou TLS. Credenciais padrão do Compose são somente para desenvolvimento. Antes de disponibilizar externamente: configurar identidade/autorização, TLS, gestão de segredos, política de retenção da outbox e dead-letter queue, backups PostgreSQL, alertas, limites de recursos e metas de disponibilidade/latência.

## Implementações futuras

- Implementar autenticação e autorização via servidor de identidade e tokenização
- Implementar criptografia de dados sensíveis em transito
- Implementar certificados TLS/SSL
- Implementar roles de acesso entre aplicações garantindo o principio do Trust-No-One
- Segregar acesso por roles de acordo com o princípio do privilégio minimo
- Adicionar cache nos serviços de consulta de consolidado
- Implementar em kubernetes para garantir melhor escalabilidade
- Evoluir a estrutura para multiplos canais de atendimento\clientes
- Implementar Ferramentar de observabilidade (ELK, Grafana, Dynatrace) para monitorar as aplicações e gerar graficos de erros
- utilizar as metricas de coletas de logs e monitoração para gerar alertas e mensagerias para os responsáveis