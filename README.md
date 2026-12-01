# Fluxo de Caixa Diário

Aplicação de controle diário de caixa para um comerciante. Registra créditos e débitos, publica eventos de forma confiável e disponibiliza o consolidado diário por uma API de relatórios.

## Serviços

- `Caixa.Api`: registra e consulta lançamentos. Persiste o lançamento e um evento na outbox em uma única transação PostgreSQL.
- `consolidado.Worker`: consome eventos do RabbitMQ, deduplica as mensagens e atualiza o consolidado diário.
- `Consolidado.Api`: expõe relatórios diários e por período, em modo de leitura.
- `Caixa.Web`: interface Blazor para registrar lançamentos e consultar o caixa e os relatórios.
- `Caixa.Core`: regras de domínio e contrato do evento compartilhado.
- `Caixa.Infrastructure`: inicialização do esquema PostgreSQL usado pelos serviços.

Caixa e Consolidado usam instâncias PostgreSQL em containers separados: a API de Caixa grava no banco `caixa`, enquanto o Worker e a API de relatórios usam o banco `consolidado`. O RabbitMQ faz a integração assíncrona entre os serviços.

## Clonar e iniciar localmente

### Pré-requisitos

- Git.
- Docker Desktop iniciado, usando containers Linux, com Docker Compose v2.
- Acesso à internet na primeira execução para baixar imagens e restaurar dependências.
- Portas `5432`, `5433`, `5672`, `8080`, `8081`, `8082` e `15672` disponíveis.

Não é necessário instalar o SDK .NET para executar a aplicação em containers.

### Preparar o repositório e as credenciais

No PowerShell:

```powershell
git clone https://github.com/DanielDaddato/SolucaoVerx.git
Set-Location SolucaoVerx
Copy-Item .env.example .env
```

Edite `.env` antes de iniciar se quiser trocar as credenciais. O Docker Compose carrega esse arquivo automaticamente. Se ele não existir, os mesmos valores de desenvolvimento definidos como padrão em `docker-compose.yml` serão usados.

| Variável | Padrão local | Uso |
| --- | --- | --- |
| `RABBITMQ_DEFAULT_USER` | `verx` | Usuário do painel RabbitMQ e da conexão AMQP das aplicações |
| `RABBITMQ_DEFAULT_PASS` | `verx_dev_password` | Senha do usuário RabbitMQ |
| `CAIXA_POSTGRES_USER` | `verx` | Usuário inicial do banco Caixa |
| `CAIXA_POSTGRES_PASSWORD` | `verx_dev_password` | Senha inicial do banco Caixa |
| `CONSOLIDADO_POSTGRES_USER` | `verx` | Usuário inicial do banco Consolidado |
| `CONSOLIDADO_POSTGRES_PASSWORD` | `verx_dev_password` | Senha inicial do banco Consolidado |

Esses valores são **somente para desenvolvimento local**. Em ambientes compartilhados, defina senhas fortes e distintas e não publique o arquivo `.env`. `CAIXA_POSTGRES_USER` e `CONSOLIDADO_POSTGRES_USER` são criados como superusuários dos respectivos containers PostgreSQL. `RABBITMQ_DEFAULT_USER` e `RABBITMQ_DEFAULT_PASS` definem a credencial do painel de administração do RabbitMQ e da conexão AMQP das aplicações. **A aplicação web e as APIs não possuem contas de administrador nem autenticação HTTP configurada.**

As variáveis de usuário e senha dos bancos e do RabbitMQ inicializam as contas quando os volumes são criados pela primeira vez. Alterar `.env` depois disso não altera automaticamente as contas que já existem nos volumes. Para recriar um ambiente local do zero, é possível remover os volumes com `docker compose down -v`, mas isso apaga os lançamentos, consolidações e dados do RabbitMQ.

### Subir os serviços

Na raiz do repositório:

```powershell
docker compose up --build -d
docker compose ps
```

Na primeira execução, o Compose constrói as aplicações e baixa as imagens de PostgreSQL e RabbitMQ. Os serviços inicializam automaticamente:

- No banco `caixa`, as tabelas `cash_entries` e `outbox_messages`.
- No banco `consolidado`, as tabelas `daily_consolidations` e `processed_messages`.
- No RabbitMQ, as exchanges `cash.entries` e `cash.entries.dead`, as filas `daily-consolidation.entries` e `daily-consolidation.entries.dead`, e o vínculo para eventos `cash.entry.created`.

Não é preciso executar scripts SQL ou criar filas manualmente. Não há usuário ou senha para a aplicação web, nem lançamentos de exemplo; os bancos começam vazios.

### Endereços para acessar do computador host

| Serviço | Endereço |
| --- | --- |
| Interface Blazor | `http://localhost:8082` |
| API de lançamentos | `http://localhost:8080` |
| Swagger / OpenAPI Caixa | `http://localhost:8080/swagger` · `http://localhost:8080/openapi/v1.json` |
| API de relatórios | `http://localhost:8081` |
| Swagger / OpenAPI Consolidado | `http://localhost:8081/swagger` · `http://localhost:8081/openapi/v1.json` |
| Painel RabbitMQ | `http://localhost:15672` |
| PostgreSQL Caixa | `localhost:5432`, banco `caixa` |
| PostgreSQL Consolidado | `localhost:5433`, banco `consolidado` |
| RabbitMQ AMQP | `localhost:5672` |

O painel RabbitMQ usa `RABBITMQ_DEFAULT_USER` e `RABBITMQ_DEFAULT_PASS`. Para conectar aos PostgreSQL a partir de uma ferramenta no host, use as portas acima, o nome do banco indicado e as credenciais correspondentes no `.env`.

### Hostnames entre containers

Dentro da rede criada pelo Compose, os serviços se encontram pelo **nome do serviço**, e usam a porta interna do container:

| Cliente | Hostname e porta | Banco / configuração |
| --- | --- | --- |
| `caixa-api` | `caixa-postgres:5432` | Banco `caixa`; `CAIXA_POSTGRES_USER` e `CAIXA_POSTGRES_PASSWORD` |
| `consolidado-api`, `consolidado-worker` | `consolidado-postgres:5432` | Banco `consolidado`; `CONSOLIDADO_POSTGRES_USER` e `CONSOLIDADO_POSTGRES_PASSWORD` |
| `caixa-api`, `consolidado-worker` | `rabbitmq:5672` | `RABBITMQ_DEFAULT_USER` e `RABBITMQ_DEFAULT_PASS` |
| `caixa-web` | `caixa-api:8080`, `consolidado-api:8080` | Chamadas internas às APIs |

Não use `localhost` como hostname de outro container: nesse caso ele apontaria para o próprio container. Todas as portas da tabela anterior são publicadas para acesso pelo host; dentro da rede Compose, as APIs usam `8080`, os PostgreSQL usam `5432` e o RabbitMQ usa `5672`.

### Validar e acompanhar

As APIs expõem health checks de prontidão:

```powershell
Invoke-RestMethod http://localhost:8080/health/ready
Invoke-RestMethod http://localhost:8081/health/ready
```

Cada chamada deve retornar `status: ready`. Para acompanhar os logs:

```powershell
docker compose logs -f caixa-api consolidado-api consolidado-worker caixa-web
```

Na primeira inicialização, aguarde alguns segundos antes de repetir a verificação de prontidão. Os serviços emitem logs estruturados em JSON; as APIs registram método HTTP, status e duração, sem corpo, cabeçalhos ou caminho da requisição.

### Parar ou reiniciar

Para parar os containers mantendo os dados:

```powershell
docker compose down
```

Para iniciar novamente sem reconstruir:

```powershell
docker compose up -d
```

Para apagar também os dados persistidos, use `docker compose down -v` **somente se aceitar perder os dados locais**.

As portas do Compose ficam publicadas no host e a aplicação não tem autenticação HTTP; use esta configuração apenas para desenvolvimento local e não a exponha diretamente à internet.

## Fluxo básico

Para registrar uma nova transação originada no POS, envie `POST /api/entries`; a API gera um GUID e retorna no campo `id`, que é o identificador único do lançamento. Use esse GUID em `GET /api/entries/{id}` para consultar a transação. Lançamentos são imutáveis: a API não oferece `PUT` nem `DELETE`; correções devem ser registradas como um novo lançamento compensatório.

```http
POST http://localhost:8080/api/entries
Content-Type: application/json

{
  "type": "Credit",
  "amount": 125.50,
  "entryDate": "2026-11-26",
  "description": "Venda balcão"
}
```

Consulte um lançamento pelo GUID em `GET http://localhost:8080/api/entries/c573bf64-9e83-4f12-a815-25281536dbf2` ou liste os lançamentos de uma data em `GET http://localhost:8080/api/entries?date=2026-11-26`. Consulte o consolidado em `GET http://localhost:8081/api/reports/daily/2026-11-26`, ou use `GET http://localhost:8081/api/reports/daily?from=2026-11-01&to=2026-11-26` para um intervalo de até 31 dias.

O relatório é assíncrono: depois de registrar um lançamento, pode haver um pequeno intervalo até o Worker processar o evento. O endpoint diário retorna `404` enquanto ainda não existe consolidado para aquela data. A API de relatórios por intervalo retorna somente dias com lançamentos.

## Testes

Os testes são separados por aplicação e espelham as camadas testadas:

- `Caixa.Core.Tests`: regras de domínio.
- `Caixa.Api.Tests`: `Controllers` e `Services`.
- `Consolidado.Api.Tests`: `Controllers` e `Services`.
- `Consolidado.Worker.Tests`: `Services`.
- `SolucaoVerx.Integration.Tests`: persistência real no PostgreSQL, consumo de eventos no RabbitMQ e teste de carga de 50 requisições/s.

Os testes unitários usam repositórios falsos e não precisam iniciar serviços externos. Os testes de integração usam Testcontainers e exigem Docker para subir instâncias efêmeras de PostgreSQL e RabbitMQ.
Os casos unitários seguem o estilo BDD `Given_When_Then`, com comentários `Dado / Quando / Então` para explicitar o cenário e o comportamento esperado.

Com SDK .NET 11 instalado:

```powershell
# Suíte completa: requer Docker para os testes de integração.
dotnet test SolucaoVerx.sln

# Apenas testes unitários: não requer Docker.
dotnet test SolucaoVerx.sln --filter "Category!=Integration"

# Apenas testes de integração: requer Docker.
dotnet test SolucaoVerx.sln --filter "Category=Integration"

# Carga: duas fases de 500 POSTs em 10 segundos (consumidor parado e recuperado).
# Cada fase exige pelo menos 95% de respostas 201; requer Docker.
dotnet test SolucaoVerx.sln --filter "LoadTest=true"
```

Sem SDK local, execute os testes unitários na imagem .NET SDK:

```powershell
docker build -f Dockerfile.tests -t solucaoverx-tests .
```

O Dockerfile de testes executa os testes unitários; para os testes de integração, execute o comando `dotnet test` no host com Docker disponível.

Os exemplos completos de requisições estão em [Caixa.Api.http](src/Caixa.Api/Caixa.Api.http) e [Consolidado.Api.http](src/Consolidado.Api/Consolidado.Api.http).

## Documentação

- [Requisitos e capacidades](docs/requisitos.md)
- [Arquitetura e responsabilidades](docs/arquitetura.md)
- [Bancos de dados: MER e dicionário de dados](docs/banco-de-dados.md)
- [Contratos das APIs e mensagens](docs/contratos.md)
- [Estimativa de custos em cloud AWS](docs/custos-cloud-aws.md)
- [ADR-001: arquitetura e tecnologias](docs/decisoes/ADR-001-arquitetura.md)
