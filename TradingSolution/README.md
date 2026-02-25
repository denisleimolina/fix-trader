# Trading Solution - FIX Protocol & Low Latency

Uma solução de trading de alta performance com motor de ordens e gateway FIX, focada em baixa latência e observabilidade.

## Tecnologias Usadas
- **Linguagem:** C# (.NET 8)
- **Protocolo:** FIX (QuickFix/n)
- **Observabilidade:** OpenTelemetry, Prometheus, Grafana
- **Infraestrutura:** Docker, Docker Compose
- **Simulação:** Python

## Como instalar e usar o projeto

### 1. Pré-requisitos
- **Docker** e **Docker Compose** instalados.
- **Python 3.x** (opcional, para rodar o script de simulação automática).
- **cURL** ou Postman (para testes manuais).

### 2. Subindo a Aplicação
Navegue até a pasta da solução e utilize o Docker Compose:

```bash
cd TradingSolution
docker compose up -d --build
```

Isso iniciará:
- **server**: Servidor FIX e motor de ordens (Porta 8081).
- **client**: Gateway FIX (Porta 8082).
- **prometheus**: Coletor de métricas (Porta 9090).
- **grafana**: Visualização de dashboards (Porta 3000).

### 3. Simulação de Tráfego
O script `simulate_traffic.py` agora possui dois modos:

- Modo de cenários (padrão): valida regras de prioridade/ordenação
```bash
cd TradingSolution
pip install requests
python simulate_traffic.py            # executa os cenários (padrão)
python simulate_traffic.py test       # equivalente ao padrão
```

  Cenários cobertos:
  - Prioridade de tempo para ordens com mesmo preço (FIFO por `CreatedAt`).
  - Ordenação por preço crescente dentro do mesmo `Symbol` e `Side`.

- Modo de simulação contínua: tráfego aleatório com inclusão/cancelamento e snapshots
```bash
python simulate_traffic.py simulate
```

Os endpoints usados pelo script estão expostos no `client` (porta 8082):
- `POST /order` — cria ordem
- `DELETE /order/{clOrdId}?symbol=SYMB&side=1|2` — cancela
- `GET /snapshot` — retorna o livro consolidado

### 4. Verificação de Métricas e Logs
- **Logs:** `docker compose logs -f client server`
- **Métricas Brutas:** `http://localhost:8082/metrics` (Client) e `http://localhost:8081/metrics` (Server).
- **Prometheus:** `http://localhost:9090`
- **Grafana:** `http://localhost:3000` (Login: admin / Senha: admin)

## Snapshot do Livro de Ordens
O endpoint `GET /snapshot` agora retorna uma lista de objetos com o formato:
```json
{
  "symbol": "PETR4",
  "side": "Buy" | "Sell",
  "quantity": 111,
  "price": 30.50
}
```

Regras de ordenação aplicadas no snapshot:
1. `Symbol` (A→Z)
2. `Side` (Buy antes de Sell)
3. `Price` (crescente)
4. `CreatedAt` (mais antigo primeiro, para mesmo preço)

## Observabilidade (OpenTelemetry)
O projeto exporta as seguintes métricas:
- `order_latency`: Latência total (T2 - T1).
- `order_latency_min_ms` / `order_latency_max_ms`: Extremos de performance.
- `order_success` / `order_error`: Taxas de sucesso e falha.
- `server_process_latency`: Tempo de processamento interno no servidor.
