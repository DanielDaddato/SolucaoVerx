# ADR-001: Arquitetura e Tecnologias

- Status: aceita para o MVP
- Data: 2026-11-26

## Contexto

O produto precisa registrar débitos e créditos, calcular saldos diários e disponibilizar relatórios. A consolidação não deve bloquear a gravação dos lançamentos e precisa sobreviver a indisponibilidade temporária do broker.

## Decisão

- C# e .NET 11 para as APIs, o Worker, a aplicação web e a biblioteca de domínio.
- Blazor Web App com renderização interativa no servidor para a interface de operação.
- ASP.NET Core Minimal APIs para `Caixa.Api` e `Consolidado.Api`, com OpenAPI e Problem Details.
- PostgreSQL com `numeric(18,2)` para valores monetários e transações ACID.
- RabbitMQ para distribuir `CashEntryCreated` do serviço de caixa ao Worker.
- Outbox transacional na API de Caixa, publisher confirms e consumidor idempotente.
- Docker Compose para execução local reproduzível da solução completa.
- Testes xUnit para regras de domínio com testes executáveis no host SDK ou na imagem oficial de SDK.
- Arquitetura orientada a eventos com três serviços de back-end de responsabilidade delimitada e uma aplicação web para a interface; os dados são separados por banco de serviço.

## Justificativas

- A fila isola o tempo de resposta do registro em relação à geração dos relatórios e absorve picos de eventos.
- Executar em containers facilita a escalabilidade horizontal ajudando a prevenir problemas de pico de utilização
- A estrutura em microsserviços facilita a inclusão de novas aplicações de dominios diferentes como um todo, mantendo a responsabilidade de cada aplicação autocontida.
- A outbox resolve a inconsistência entre gravar no banco e publicar no broker sem exigir transação distribuída.
- PostgreSQL oferece precisão decimal, constraints, transações e bloqueio `SKIP LOCKED` para publicar outbox com concorrência controlada.
- Minimal APIs reduzem o boilerplate para os poucos recursos HTTP atuais; OpenAPI mantém o contrato visível.
- Docker Compose fornece as mesmas dependências usadas por desenvolvimento e validação, sem exigir instalações locais de PostgreSQL/RabbitMQ.
- Separar bancos por serviço é uma evolução quando autonomia, escala ou segurança exigirem.

## Consequências e riscos

- O consolidado é eventualmente consistente e pode atrasar em relação ao registro, podendo divergir do valor total de transações em alguns momentos.
- Autenticação, TLS, segredos gerenciados, migrations versionadas, métricas e políticas de retenção ainda devem ser definidos para produção.
- Metas quantitativas de disponibilidade, throughput e latência dependem de requisitos do negócio ainda não fornecidos.