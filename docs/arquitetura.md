# Arquitetura & Decisões de Banco de Dados — Conexão Solidária

## 1. Diagrama de Arquitetura

```mermaid
flowchart TB
    Client["Cliente (Web UI / Postman / Swagger)"]
    Web["ConexaoSolidaria.Web (Nginx)"]
    GW["ConexaoSolidaria.Gateway (Ocelot API Gateway)"]

    UsersAPI["UsersAPI (.NET 8)<br/>Auth JWT, RBAC, Cadastro Doador"]
    CampaignsAPI["CampaignsAPI (.NET 8)<br/>Campanhas, Transparência, Intenção Doação"]
    Worker["DonationsWorker (.NET 8)<br/>Consumer Assíncrono"]

    PG[("PostgreSQL 16<br/>Schemas: users & campaigns<br/>ACID / Transacional")]
    Redis[("Redis 7<br/>Cache Distribuído<br/>Painel de Transparência")]
    RMQ[["RabbitMQ<br/>Exchange: conexao.solidaria.events<br/>Queue: doacoes.recebidas"]]

    Prom["Prometheus<br/>Scrape /metrics"]
    Graf["Grafana<br/>Dashboards em Tempo Real"]

    Client --> Web
    Client --> GW
    Web --> GW

    GW --> UsersAPI
    GW --> CampaignsAPI

    UsersAPI --> PG
    CampaignsAPI --> PG
    CampaignsAPI --> Redis
    CampaignsAPI -- "Publica DoacaoRecebidaEvent" --> RMQ

    RMQ -- "Consome evento" --> Worker
    Worker -- "Atualiza ValorTotalArrecadado + Registra Doação" --> PG
    Worker -- "Invalida chave de cache" --> Redis

    Prom -. "Coleta /metrics" .-> UsersAPI
    Prom -. "Coleta /metrics" .-> CampaignsAPI
    Prom -. "Coleta /metrics" .-> Worker
    Prom -. "Coleta /metrics" .-> GW
    Graf --> Prom
```

---

## 2. Justificativa da Escolha dos Bancos de Dados (Persistência Poliglota)

A plataforma **Conexão Solidária** adota a estratégia de **Persistência Poliglota**, combinando **PostgreSQL (Relacional)** e **Redis (Chave-Valor em Memória)**. Cada tecnologia foi selecionada de acordo com o perfil de carga, consistência e criticidade de cada funcionalidade.

### 2.1. Por que PostgreSQL como Banco Principal?
1. **Integridade Transacional (ACID) para Dados Financeiros:** O processamento de doações e a atualização do `ValorTotalArrecadado` nas campanhas exigem transações atômicas. No `DonationsWorker`, o registro da doação (com verificação de idempotência via `EventoId` único) e o incremento do saldo da campanha ocorrem dentro de uma única transação no PostgreSQL, eliminando riscos de inconsistência ou duplicidade.
2. **Restrições Estritas de Unicidade e Relacionamento:** O requisito de cadastro de doadores impõe que `Email` e `Cpf` sejam estritamente únicos no banco. Índices `UNIQUE` nativos do PostgreSQL garantem essa integridade no nível de banco de dados, mesmo sob requisições concorrentes.
3. **Isolamento Lógico por Schema:** Utilizamos schemas separados (`users` para `UsersAPI` e `campaigns` para `CampaignsAPI`/`DonationsWorker`), mantendo separação lógica entre contextos delimitados (Bounded Contexts) enquanto simplificamos o provisionamento local em Kubernetes.
4. **Ecossistema Madura com .NET 8 e EF Core:** O provedor `Npgsql` oferece excelente desempenho, suporte nativo a tipos `numeric(18,2)` para precisão monetária (evitando erros de ponto flutuante) e baixo consumo de memória em containers.

### 2.2. Por que Redis como Banco de Cache Complementar?
1. **Perfil de Leitura Intensa no Painel de Transparência Público:** O endpoint público `GET /api/transparencia` tende a receber picos de acessos simultâneos (especialmente durante campanhas divulgadas em redes sociais), enquanto os dados só mudam quando uma campanha é alterada ou uma nova doação é consolidada.
2. **Redução de Latência e Proteção do PostgreSQL:** Armazenar a projeção das campanhas ativas em memória no Redis (chave `transparency:active_campaigns`) reduz drasticamente o tempo de resposta e poupa conexões do banco relacional para escritas críticas (cadastros e consolidação de doações).
3. **Consistência Ativa via Cache Eviction (Invalidação Orientada a Eventos):** Para evitar dados defasados, o cache possui TTL curto de segurança (2 minutos) **e** é invalidado imediatamente em dois pontos:
   - Pela `CampaignsAPI`, quando um `GestorONG` cria ou edita uma campanha.
   - Pelo `DonationsWorker`, logo após confirmar no PostgreSQL uma nova doação recebida pelo RabbitMQ.
4. **Visibilidade em Observabilidade:** O cabeçalho HTTP `X-Cache: HIT/MISS` e as métricas Prometheus `conexao_solidaria_transparency_cache_hits_total` permitem comprovar em tempo real no Grafana o ganho de eficiência do cache.
