# Estimativa de custos em cloud — AWS

Estimativa preliminar para executar a SolucaoVerx na AWS, considerando a arquitetura atual (APIs, Worker, RabbitMQ e dois bancos PostgreSQL lógicos) e componentes futuros de identidade e observabilidade. Os valores servem para planejamento e não são uma cotação da AWS.

## Premissas

- Região: South America (São Paulo), `sa-east-1`.
- Operação contínua, 24 horas por dia, durante um mês de referência de 730 horas.
- Carga de referência: 50 requisições HTTP por segundo sustentadas, ou aproximadamente 129,6 milhões de requisições por mês. O tamanho dos payloads, a proporção entre leitura e escrita e o tempo de processamento não foram especificados.
- Linux On-Demand, sem Savings Plans, Reserved Instances, créditos promocionais ou Free Tier.
- EKS distribuído em três Availability Zones. As APIs, o Worker e RabbitMQ executam nos nós de aplicação; os recursos de CPU e memória do RabbitMQ estão considerados nessa capacidade.
- Cada cenário mantém os bancos lógicos `caixa` e `consolidado`. O cenário gerenciado pode hospedá-los inicialmente no mesmo serviço/cluster PostgreSQL; isso não cria isolamento entre eles.
- O cenário 1 executa Keycloak, Grafana, Prometheus e a pilha ELK em containers. Para alta disponibilidade, considera duas réplicas do Keycloak e três nós para o cluster de busca/logs.
- O cenário 2 usa Amazon Cognito para autenticação de usuários, Amazon Managed Grafana, Amazon OpenSearch Service e CloudWatch para métricas e traces.
- Dimensionamento de observabilidade para comparação: até 10 GB de logs por dia, 30 dias de retenção e amostragem inicial de 5% dos traces. São hipóteses de orçamento, não medições do sistema.
- Autenticação considera até 1.000 usuários ativos por mês com login direto. Não inclui autenticação máquina a máquina, federação empresarial, MFA por SMS nem envio de e-mails.
- Valores em dólares americanos (USD), antes de impostos. Não foi aplicada conversão para reais, pois o câmbio varia.

## Resumo mensal

| Cenário | Estimativa mensal | Resiliência e operação |
|---|---:|---|
| 1 — Containers no EKS, incluindo Keycloak e observabilidade, PostgreSQL autogerenciado | **US$ 2.200–3.400** | A equipe opera banco, identidade e stack de métricas/logs; requer planejar atualizações, failover, retenção e recuperação. |
| 2 — EKS, RDS e serviços gerenciados de identidade e observabilidade | **US$ 2.500–5.300** | Menos componentes para operar diretamente; custo varia com ingestão, retenção, tamanho do domínio OpenSearch e uso de autenticação. |

As faixas são deliberadamente aproximadas e incluem os componentes novos descritos abaixo. O segundo cenário pode custar mais por transferir armazenamento, ingestão e computação de observabilidade para serviços cobrados por uso; em contrapartida, reduz o trabalho de operação dos clusters e componentes gerenciados.

## Cenário 1 — Containers no EKS

Uma referência inicial é um cluster EKS em três zonas, com três nós de aplicação, três nós dedicados ao PostgreSQL e capacidade adicional para identidade e observabilidade. Keycloak, Grafana, Prometheus, OpenTelemetry Collector, Jaeger e Elasticsearch/Logstash/Kibana executam em containers. A estimativa considera três nós de busca/logs, duas réplicas do Keycloak e aproximadamente 1 TiB de volumes persistentes para índices, métricas e dados operacionais.

| Componente | Referência mensal (USD) | Premissa |
|---|---:|---|
| EKS control plane | 73 | Um cluster em suporte padrão, a US$ 0,10/h. |
| EC2 para aplicação, Worker e RabbitMQ | 320–460 | Três nós Linux de classe geral, continuamente ligados. |
| EC2 dedicado ao PostgreSQL | 320–460 | Três nós Linux de classe geral, continuamente ligados. |
| EC2 para ELK, Keycloak e observabilidade | 1.100–1.700 | Três nós de busca/logs e dois nós de capacidade adicional para Keycloak, Grafana, Prometheus e Jaeger; classes e colocação precisam ser validadas por teste. |
| EBS, snapshots e armazenamento | 150–350 | Aproximadamente 1 TiB para logs, métricas e banco, mais snapshots; depende de IOPS, replicação e retenção. |
| NAT Gateway | 140–215 | Dois gateways e tráfego de processamento de baixo a moderado. |
| Application Load Balancer | 30–70 | Um balanceador, variando conforme horas e unidades de capacidade. |
| CloudWatch para logs operacionais AWS | 25–75 | Uso básico; a telemetria de aplicação é armazenada na stack autogerenciada. |
| **Total de referência** | **aprox. 2.200–3.400** | Não inclui transferência de dados de saída para a internet. |

O ELK exige operação da equipe para atualizações, segurança, index lifecycle/expurgo, dimensionamento de shards, snapshots e recuperação. Três nós não garantem alta disponibilidade por si só: topologia, réplicas de índice, distribuição entre zonas e capacidade devem ser configuradas e testadas. Grafana e Keycloak também precisam de configuração de alta disponibilidade; a estimativa presume que os dados de configuração podem usar o PostgreSQL existente, compartilhando sua capacidade e domínio de falha.

Os preços reais de EC2 e EBS dependem da família/tamanho escolhidos e da região. A estimativa de nós é uma referência de capacidade, não uma afirmação de que esse dimensionamento sustentará 50 req/s: CPU, memória, latência do banco e comportamento do RabbitMQ precisam ser medidos com teste de carga.

## Cenário 2 — Serviços gerenciados AWS

EKS continua hospedando as APIs, o Worker e RabbitMQ; os bancos lógicos usam Amazon RDS for PostgreSQL Multi-AZ. Amazon Cognito atende autenticação interativa, Amazon Managed Grafana fornece dashboards, Amazon OpenSearch Service recebe logs e CloudWatch recebe métricas e traces. OpenTelemetry Collector/Fluent Bit podem encaminhar os dados sem manter os componentes de coleta como serviços próprios.

| Componente | Referência mensal (USD) | Premissa |
|---|---:|---|
| EKS control plane | 73 | Um cluster em suporte padrão, a US$ 0,10/h. |
| EC2 para aplicação, Worker e RabbitMQ | 320–920 | Três a seis nós, conforme autoscaling e utilização. |
| Amazon RDS for PostgreSQL | 450–950 | Classe de uso geral em Multi-AZ; a parte superior contempla maior capacidade e/ou réplica de leitura. |
| Armazenamento, I/O e backups do RDS | 25–100 | Aproximadamente 100 GiB como ponto de partida; I/O, crescimento e retenção podem elevar o custo. |
| EBS para nós EKS | 20–60 | Discos dos nós de aplicação. |
| NAT Gateway | 140–215 | Dois gateways e tráfego de processamento de baixo a moderado. |
| Application Load Balancer | 30–70 | Um balanceador, variando conforme horas e unidades de capacidade. |
| Amazon Cognito | 0 na premissa | Até 1.000 usuários ativos/mês em login direto, dentro da franquia publicada para Lite/Essentials; federação e autenticação máquina a máquina não estão incluídas. |
| Amazon Managed Grafana | 9–50 | Uma licença Editor mínima e até alguns usuários ativos Viewer/Editor; não inclui plugins Enterprise. |
| Amazon OpenSearch Service | 1.200–2.000 | Domínio de produção Multi-AZ com standby, três nós de gerenciamento, capacidade de dados, aproximadamente 1 TiB de armazenamento e retenção de 30 dias; validar ingestão e tamanho de instância no Calculator. |
| CloudWatch para métricas, traces e logs de plataforma | 200–700 | Hipótese de 5% de amostragem de traces; logs de aplicação (até 10 GB/dia) vão diretamente ao OpenSearch para evitar contabilizar a ingestão duas vezes. |
| Endpoints privados e tráfego entre serviços | 30–100 | Estimativa para conectividade privada e tráfego; depende dos endpoints escolhidos e dos GB processados. |
| **Total de referência** | **aprox. 2.500–5.300** | Não inclui transferência de dados de saída para a internet. |

O Amazon RDS assume parte da manutenção do banco, como backups automatizados e failover Multi-AZ. A aplicação ainda precisa tratar conexões interrompidas, configurar credenciais e permissões, monitorar capacidade e testar restauração. Para escalar leituras, a aplicação deve direcionar consultas compatíveis para uma réplica; leituras de relatórios podem exigir atenção à consistência eventual já existente no sistema.

O Amazon Cognito não é uma substituição direta de Keycloak: fluxos, federação, claims e políticas precisam ser adaptados. Amazon OpenSearch Service é uma alternativa gerenciada para busca e logs, mas não é o produto Elastic Stack; Fluent Bit/Data Prepper e OpenSearch Dashboards substituem partes do papel de Logstash e Kibana, com diferenças de compatibilidade e operação. A estimativa do cenário 1 não inclui licença ou suporte comercial Elastic; considera uma distribuição e recursos sem custo de licença adicional.

## Conclusão e matriz comparativa

| Critério | Cenário 1 — Containers no EKS | Cenário 2 — Serviços gerenciados AWS |
|---|---|---|
| Estimativa mensal | **US$ 2.200–3.400** | **US$ 2.500–5.300** |
| Banco de dados | PostgreSQL autogerenciado; equipe responsável por replicação, failover, backup, atualizações e recuperação. | RDS PostgreSQL Multi-AZ; AWS automatiza parte da operação, mas dimensionamento, conexões e testes de restauração continuam sob responsabilidade da equipe. |
| Identidade | Keycloak em containers; controle dos fluxos e configuração, com operação de atualizações e disponibilidade. | Cognito; menos infraestrutura para manter, mas exige adaptar fluxos e políticas e pode cobrar por federação ou uso M2M. |
| Logs, métricas e traces | Elasticsearch/Logstash/Kibana, Prometheus, Jaeger e Grafana autogerenciados; maior liberdade de configuração. | OpenSearch, CloudWatch e Managed Grafana; serviços operados pela AWS, cobrados conforme capacidade e ingestão. |
| Esforço operacional | **Alto** — equipe mantém mais componentes stateful, seus upgrades, segurança, retenção e recuperação. | **Moderado** — menos operação de infraestrutura, mas ainda exige configuração, observabilidade, integração, controle de custos e resposta a incidentes. |
| Escalabilidade | Depende de capacidade no EKS, configuração dos operadores e testes; escala implica administrar mais nós e armazenamento. | Alguns serviços oferecem capacidade gerenciada e opções de escala; o crescimento de logs, métricas e traces também aumenta a conta. |
| Controle e portabilidade | Maior controle sobre componentes e configurações; esforço de migração tende a ser menor para tecnologias portáveis. | Maior integração com AWS; Cognito e CloudWatch/OpenSearch criam diferenças e possível dependência de APIs e recursos proprietários. |
| Principal risco | Falhas ou configuração inadequada em banco, identidade ou observabilidade ficam mais diretamente a cargo da equipe. | Custos variáveis e adaptação funcional; serviço gerenciado reduz tarefas operacionais, mas não elimina decisões de arquitetura nem responsabilidade sobre os dados. |

### Prós e contras

**Cenário 1 — containers no EKS**

- **Prós:** maior controle sobre Keycloak e a stack de observabilidade; possibilidade de usar ferramentas e configurações portáveis; faixa estimada tende a ser menor que a do cenário gerenciado.
- **Contras:** maior esforço de operação e necessidade de experiência com Kubernetes, PostgreSQL, Elastic Stack e recuperação; capacidade ociosa e armazenamento precisam ser planejados; alta disponibilidade depende de configuração e testes próprios.

**Cenário 2 — serviços gerenciados AWS**

- **Prós:** reduz a manutenção direta de banco, identidade e componentes de observabilidade; facilita começar com recursos gerenciados e transferir parte das tarefas de disponibilidade e atualização para a AWS.
- **Contras:** custo potencialmente maior e mais variável, especialmente com ingestão/retenção de telemetria; exige adaptar Keycloak/ELK a Cognito/OpenSearch/CloudWatch; aumenta a dependência dos serviços e integrações AWS.

**Recomendação:** escolher o cenário 1 se a equipe já domina a operação dessas plataformas e prioriza controle e portabilidade, aceitando assumir plantão, atualização e recuperação. Escolher o cenário 2 se reduzir carga operacional e acelerar a entrega forem mais importantes que minimizar a conta, após validar compatibilidade de identidade e estimar a telemetria real. As faixas se sobrepõem e são sensíveis a volume, retenção e dimensionamento; antes da decisão, recomenda-se um teste de carga e um piloto de ingestão com dados representativos.

## Custos que podem alterar a estimativa

- **Tráfego de saída:** não incluído. O volume depende do tamanho médio das respostas e do tráfego público; estime-o no AWS Pricing Calculator.
- **NAT Gateway:** a tarifa horária é cobrada mesmo sem tráfego; há cobrança adicional por GB processado e por transferência entre zonas. VPC endpoints para serviços compatíveis podem reduzir tráfego pelo NAT.
- **Logs e métricas:** ingestão, retenção e consultas no CloudWatch são variáveis. Defina retenção e alarmes para evitar crescimento inesperado.
- **Identidade:** a franquia do Cognito depende do tipo de login e do nível contratado. Federação SAML/OIDC, usuários acima das franquias, SMS/MFA e autenticação máquina a máquina podem gerar custos adicionais. A cobrança por tokens M2M não está refletida na tabela.
- **Observabilidade:** cada 1 GB/dia adicional de logs representa aproximadamente 30 GB/mês de ingestão antes de considerar índices, réplicas e retenção. OpenSearch, armazenamento e consultas podem crescer rapidamente; reduza volume com filtros, amostragem e políticas de expurgo.
- **Banco:** armazenamento, IOPS, backups além da franquia aplicável, réplicas e mudanças de classe alteram o total. Três bancos PostgreSQL lógicos não precisam necessariamente de três instâncias, mas compartilhar uma instância também compartilha capacidade e domínio de falha.
- **Disponibilidade e recuperação:** cópia em outra região, ambientes de homologação, WAF, Route 53, certificados, Secrets Manager, suporte AWS e ferramentas externas de observabilidade não estão incluídos.
- **Escala acima da referência:** cada nó de aplicação adicional, réplica de banco ou aumento de classe acrescenta custo. O autoscaling não elimina o custo de manter capacidade mínima para alta disponibilidade.

## Como refinar antes da implantação

1. Definir proporção entre leituras e gravações, tamanho médio das respostas, retenção dos lançamentos e RPO/RTO.
2. Executar teste de carga representativo em 50 req/s e observar CPU, memória, conexões, IOPS, latência p95/p99 e fila do RabbitMQ.
3. Inserir as quantidades medidas no [AWS Pricing Calculator](https://calculator.aws/) selecionando São Paulo (`sa-east-1`), Linux On-Demand e 730 horas/mês.
4. Comparar On-Demand com compromissos de 1 ou 3 anos somente depois de estabilizar o perfil de uso.
5. Criar AWS Budgets e alarmes de custo antes de disponibilizar o ambiente.

## Fontes de preços

Preços consultados em 1º de dezembro de 2026. As páginas oficiais podem mudar e o preço final depende da região, configuração e utilização:

- [Amazon EKS — preços](https://aws.amazon.com/eks/pricing/) — inclui a tarifa horária do cluster; nós EC2, discos e outros recursos são cobrados separadamente.
- [Amazon EC2 — preços On-Demand](https://aws.amazon.com/ec2/pricing/on-demand/) — instâncias e transferência de dados.
- [Amazon RDS for PostgreSQL — preços](https://aws.amazon.com/rds/postgresql/pricing/) — instâncias, implantação Multi-AZ, armazenamento, I/O e backups.
- [Amazon VPC — preços](https://aws.amazon.com/vpc/pricing/) — NAT Gateway e processamento de tráfego.
- [Elastic Load Balancing — preços](https://aws.amazon.com/elasticloadbalancing/pricing/) — horas e unidades de capacidade do Application Load Balancer.
- [Amazon Cognito — preços](https://aws.amazon.com/cognito/pricing/) — MAUs, níveis de serviço, federação e tokens M2M.
- [Amazon Managed Grafana — preços](https://aws.amazon.com/grafana/pricing/) — licenças de usuários ativos por workspace.
- [Amazon OpenSearch Service — preços](https://aws.amazon.com/opensearch-service/pricing/) — instâncias, armazenamento e transferência.
- [Amazon CloudWatch — preços](https://aws.amazon.com/cloudwatch/pricing/) — logs, métricas, traces e Application Signals.
- [AWS Pricing Calculator](https://calculator.aws/) — ferramenta recomendada para gerar a cotação com os recursos e a região finais.
