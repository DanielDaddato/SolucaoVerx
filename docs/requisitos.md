# Requisitos e Capacidades

## Contexto

O sistema atende um comerciante e um caixa. O escopo inicial é registrar lançamentos de entrada e saída e disponibilizar o total consolidado por data de operação.

## Domínios funcionais e capacidades

| Domínio | Capacidade de negócio | Serviço responsável |
|---|---|---|
| Gestão de caixa | Registrar crédito e débito de forma rastreável | `Caixa.Api` |
| Gestão de caixa | Consultar os lançamentos de uma data | `Caixa.Api` |
| Consolidação financeira | Agregar créditos, débitos, saldo líquido e quantidade de lançamentos por data | `consolidado.Worker` |
| Relatórios financeiros | Consultar o consolidado diário ou um intervalo de datas | `Consolidado.Api` |
| Integração | Entregar eventos de lançamento ao serviço de consolidação | RabbitMQ e outbox da `Caixa.Api` |

## Requisitos funcionais

| ID | Requisito | Critério de aceite |
|---|---|---|
| RF-01 | Registrar lançamento de crédito ou débito originado no POS | `POST` gera um GUID único, retorna `201 Created` e informa a localização do recurso |
| RF-02 | Validar os dados financeiros | Valor positivo com até duas casas decimais; descrição de 1 a 250 caracteres; data obrigatória |
| RF-03 | Preservar a imutabilidade dos lançamentos | Lançamentos existentes não podem ser alterados ou excluídos; correções são novos lançamentos compensatórios |
| RF-04 | Consultar lançamentos | Consulta por GUID do lançamento ou data de operação |
| RF-05 | Publicar lançamento criado | Persistência do lançamento e da outbox acontece na mesma transação; publicação aguarda confirmação do RabbitMQ |
| RF-06 | Consolidar por dia | Worker soma créditos, débitos, saldo líquido e quantidade; uma mensagem repetida não altera o total novamente |
| RF-07 | Consultar relatório de um dia | Retorna o consolidado da data ou `404` enquanto não houver projeção |
| RF-08 | Consultar período | Retorna dias com lançamentos para um intervalo inclusivo de até 31 dias |
| RF-09 | Expor saúde e contrato da API | Endpoints de saúde e documento OpenAPI disponíveis nos serviços HTTP |
| RF-10 | Disponibilizar interface de caixa | Aplicação web permite registrar lançamentos e consultar movimentações e relatórios |

## Regras de negócio e premissas

- Tipos de lançamento: `Credit` e `Debit`.
- O valor é armazenado como decimal de precisão fixa, maior que zero e com no máximo duas casas decimais.
- Moeda inicial: BRL. Não há conversão cambial.
- Saldo diário líquido: soma dos créditos da data menos a soma dos débitos da mesma data.
- Não há saldo de abertura nem transporte automático de saldo de dias anteriores nesta versão.
- Débitos podem superar créditos; o saldo líquido diário pode ser negativo.
- A data de operação é fornecida pelo cliente como `DateOnly`; a data do lançamento não é inferida do fuso horário do servidor.
- Lançamentos são imutáveis nesta versão. Correções devem ser registradas como um novo lançamento compensatório.
- Não há separação por comerciante, filial ou múltiplos caixas no escopo inicial.

## Requisitos não funcionais

| ID | Requisito | Decisão/limite inicial |
|---|---|---|
| RNF-01 | Integridade de escrita | PostgreSQL transacional; lançamento e outbox gravados juntos |
| RNF-02 | Entrega resiliente | Outbox, mensagens persistentes e confirmação do publisher; consumidor com ACK manual |
| RNF-03 | Processamento idempotente | `processed_messages` e atualização do agregado na mesma transação |
| RNF-04 | Consistência | Relatório eventualmente consistente; atraso depende do processamento do Worker |
| RNF-05 | Recuperação local | Volumes Docker preservam banco e broker entre reinicializações |
| RNF-06 | Segurança de configuração | Credenciais via variáveis de ambiente; valores Compose padrão servem apenas para desenvolvimento |
| RNF-07 | Observabilidade | Logs estruturados para publicação, consumo, falha e duplicidade; health checks HTTP e de infraestrutura |
| RNF-08 | Testabilidade | Testes unitários das regras do domínio, executáveis localmente ou na imagem SDK |
| RNF-09 | Disponibilidade/latência | Metas de SLA, throughput e retenção ainda precisam ser definidas pelo negócio antes de produção |
| RNF-10 | Segurança de acesso | Autenticação, autorização, TLS e gestão de segredos externos não fazem parte do MVP e são obrigatórios antes de exposição pública |

## Fora do escopo atual

Autenticação de usuários, múltiplos caixas/comerciantes, edição ou exclusão de lançamentos, saldo acumulado, exportação CSV/PDF, reconciliação bancária e metas de operação em produção.