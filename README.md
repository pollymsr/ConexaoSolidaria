# Conexão Solidária — ONG Esperança Solidária

Plataforma digital de gestão de campanhas de arrecadação, cadastro de doadores, painel de transparência público e processamento assíncrono de doações, desenvolvida em **.NET 8** com arquitetura de **Microsserviços**, **API Gateway (Ocelot)**, **RabbitMQ**, **PostgreSQL + Redis**, **Kubernetes**, **Prometheus + Grafana** e **CI/CD no GitHub Actions**.

---

## Arquitetura da Solução

| Serviço / Componente | Responsabilidade | Porta (Docker) | Porta (K8s NodePort) |
| :--- | :--- | :---: | :---: |
| **Web Frontend** (`ConexaoSolidaria.Web`) | Painel de Transparência, Cadastro, Login, Doação e Gestão de Campanhas | `3000` | `30000` |
| **API Gateway** (`ConexaoSolidaria.Gateway`) | Roteamento unificado com **Ocelot** para os microsserviços | `8080` | `30080` |
| **UsersAPI** (`ConexaoSolidaria.UsersAPI`) | Cadastro de Doador (CPF + BCrypt), Login JWT e RBAC (`GestorONG` / `Doador`) | `5001` | ClusterIP (`8080`) |
| **CampaignsAPI** (`ConexaoSolidaria.CampaignsAPI`) | Gestão de Campanhas, Painel Público (Redis) e Publicação de Doação (RabbitMQ) | `5002` | ClusterIP (`8080`) |
| **DonationsWorker** (`ConexaoSolidaria.DonationsWorker`) | Consumer RabbitMQ que processa `DoacaoRecebidaEvent`, atualiza o PostgreSQL e invalida o Redis | `5003` | ClusterIP (`8080`) |
| **RabbitMQ Management** | Interface web de filas e mensagens (`guest` / `guest`) | `15672` | `31672` |
| **Prometheus** | Coleta de métricas `/metrics` de todos os microsserviços | `9090` | `30090` |
| **Grafana** | Dashboard pré-configurado em tempo real (`admin` / `admin`) | `3001` | `30031` |

> Consulte o diagrama completo e a justificativa da escolha dos bancos **PostgreSQL + Redis** em [`docs/arquitetura.md`](docs/arquitetura.md).

---

## Pré-requisitos

* [Docker Desktop](https://www.docker.com/products/docker-desktop/) (com **Kubernetes** habilitado nas configurações para execução em cluster) ou Kind / Minikube
* [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (opcional, para rodar build e testes localmente)
* `kubectl` configurado apontando para o cluster local

---

## Como Executar Localmente

### Opção 1: Subir tudo com Docker Compose (Mais rápido para testar)

```bash
git clone https://github.com/pollymsr/ConexaoSolidaria.git
cd ConexaoSolidaria
docker compose up -d --build
```

Acesse:
* **Aplicação Web (Painel de Transparência):** http://localhost:3000
* **API Gateway (Ocelot):** http://localhost:8080
* **Swagger UsersAPI:** http://localhost:5001/swagger
* **Swagger CampaignsAPI:** http://localhost:5002/swagger
* **RabbitMQ UI:** http://localhost:15672 (`guest` / `guest`)
* **Grafana Dashboard:** http://localhost:3001 (`admin` / `admin`)
* **Prometheus:** http://localhost:9090

---

### Opção 2: Executar no Cluster Kubernetes (Docker Desktop K8s / Minikube / Kind)

1. Construa as imagens Docker localmente:
   ```bash
   docker compose build
   ```
   *(Se estiver usando **Minikube** ou **Kind**, carregue as imagens no cluster com `minikube image load ...` ou `kind load docker-image ...`)*

2. Aplique todos os manifestos Kubernetes (Namespace, ConfigMaps, Secrets, Bancos, Mensageria, Observabilidade e Microsserviços):
   ```bash
   kubectl apply -f k8s/
   ```

3. Verifique os pods rodando em tempo real:
   ```bash
   kubectl get pods -n conexao-solidaria
   kubectl get svc -n conexao-solidaria
   ```

4. Acesse os serviços via `NodePort`:
   * **Frontend Web:** http://localhost:30000
   * **API Gateway:** http://localhost:30080
   * **RabbitMQ Management:** http://localhost:31672 (`guest` / `guest`)
   * **Grafana:** http://localhost:30031 (`admin` / `admin`)
   * **Prometheus:** http://localhost:30090

---

## Credenciais Padrão (Ambiente de Desenvolvimento)

Um usuário **GestorONG** é criado automaticamente na inicialização da `UsersAPI`:
* **E-mail:** `gestor@esperancasolidaria.org.br`
* **Senha:** `Gestor@123`
* **Role:** `GestorONG`

---

## Fluxo de Demonstração (Endpoints Principais via Gateway)

1. **Login como GestorONG** (`POST /api/auth/login`) -> retorna Token JWT com role `GestorONG`.
2. **Criar Campanha** (`POST /api/campanhas`, header `Authorization: Bearer <token_gestor>`) -> valida meta > 0 e data fim no futuro.
3. **Cadastrar Doador Público** (`POST /api/auth/register`) -> valida CPF, e-mail único, salva senha com hash **BCrypt** e retorna Token JWT com role `Doador`.
4. **Enviar Intenção de Doação** (`POST /api/doacoes`, header `Authorization: Bearer <token_doador>`):
   ```json
   {
     "idCampanha": "<GUID_DA_CAMPANHA>",
     "valorDoacao": 150.00
   }
   ```
   * A `CampaignsAPI` retorna `202 Accepted` e publica `DoacaoRecebidaEvent` na fila `doacoes.recebidas` do **RabbitMQ** (sem atualizar o saldo no banco).
   * O `DonationsWorker` consome a fila, persiste a doação com idempotência, soma o `ValorTotalArrecadado` no **PostgreSQL** e invalida o cache no **Redis**.
5. **Consultar Painel de Transparência Público** (`GET /api/transparencia`) -> retorna apenas campanhas `Ativa` já com o novo `valorTotalArrecadado` atualizado pelo Worker.

---

## Executando Testes Unitários (xUnit)

```bash
dotnet test ConexaoSolidaria.sln
```
