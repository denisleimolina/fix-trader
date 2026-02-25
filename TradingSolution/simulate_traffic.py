
import requests
import time
import random
import uuid

BASE_URL = "http://localhost:8082"
SYMBOLS = ["PETR4", "VALE3"]
SIDES = ["1", "2"]


def send_order(cl_ord_id=None, symbol=None, side=None, quantity=None, price=None):
    cl_ord_id = cl_ord_id or str(uuid.uuid4())[:8]
    symbol    = symbol   or random.choice(SYMBOLS)
    side      = side     or random.choice(SIDES)
    quantity  = quantity or random.randint(1, 99999)
    price     = price    or round(random.uniform(10.0, 500.0), 2)

    payload = {
        "clOrdId":  cl_ord_id,
        "symbol":   symbol,
        "side":     side,
        "quantity": quantity,
        "price":    price
    }

    try:
        start    = time.time()
        response = requests.post(f"{BASE_URL}/order", json=payload)
        elapsed  = (time.time() - start) * 1000
        status   = "OK" if response.status_code == 200 else f"FAIL({response.status_code})"
        print(f"  [ORDER] {cl_ord_id} | {symbol} {side} qty={quantity} price={price} | {status} {elapsed:.1f}ms")
        return cl_ord_id, symbol, side
    except Exception as e:
        print(f"  [ORDER] Error: {e}")
        return None


def cancel_order(cl_ord_id, symbol, side):
    try:
        start    = time.time()
        response = requests.delete(f"{BASE_URL}/order/{cl_ord_id}?symbol={symbol}&side={side}")
        elapsed  = (time.time() - start) * 1000
        status   = "OK" if response.status_code == 200 else f"FAIL({response.status_code})"
        print(f"  [CANCEL] {cl_ord_id} | {symbol} {side} | {status} {elapsed:.1f}ms")
    except Exception as e:
        print(f"  [CANCEL] Error: {e}")


def get_snapshot(label=""):
    try:
        response = requests.get(f"{BASE_URL}/snapshot")
        if response.status_code == 200:
            orders = response.json()
            tag    = f" [{label}]" if label else ""
            print(f"\n  [SNAPSHOT]{tag} {len(orders)} ordens vivas:")
            for o in orders:
                side_str = "Buy " if o['side'] == "Buy" else "Sell"
                print(f"    {o['symbol']} | {side_str} | qty={o['quantity']:>6} | price={o['price']:.2f}")
            print()
            return orders
        else:
            print(f"  [SNAPSHOT] Error: {response.status_code}")
            return []
    except Exception as e:
        print(f"  [SNAPSHOT] Error: {e}")
        return []


# ──────────────────────────────────────────────
# CENÁRIO: prioridade de tempo para mesmo preço
# ──────────────────────────────────────────────
def test_time_priority():
    print("=" * 60)
    print("CENÁRIO: Prioridade de tempo para ordens de mesmo preço")
    print("=" * 60)
    print("Enviando 3 ordens PETR4 Buy ao preço 30.50:")
    print("  Ordem A (qty=111) → enviada primeiro")
    print("  Ordem B (qty=222) → enviada depois")
    print("  Ordem C (qty=333) → enviada por último")
    print()

    id_a = f"A-{str(uuid.uuid4())[:4]}"
    id_b = f"B-{str(uuid.uuid4())[:4]}"
    id_c = f"C-{str(uuid.uuid4())[:4]}"

    send_order(cl_ord_id=id_a, symbol="PETR4", side="1", quantity=111, price=30.50)
    time.sleep(0.3)
    send_order(cl_ord_id=id_b, symbol="PETR4", side="1", quantity=222, price=30.50)
    time.sleep(0.3)
    send_order(cl_ord_id=id_c, symbol="PETR4", side="1", quantity=333, price=30.50)
    time.sleep(0.3)

    orders = get_snapshot("após inserção A→B→C")

    # Filtrar apenas as 3 ordens do cenário
    relevant = [o for o in orders if o["quantity"] in (111, 222, 333) and o["symbol"] == "PETR4"]

    if len(relevant) >= 3:
        expected = [111, 222, 333]
        actual   = [o["quantity"] for o in relevant[:3]]
        passed   = actual == expected
        print(f"  Resultado esperado : {expected}")
        print(f"  Resultado recebido : {actual}")
        print(f"  {'✅ PASSOU' if passed else '❌ FALHOU'}")
    else:
        print("  Não foi possível validar — ordens não encontradas no snapshot")

    # Limpeza
    print("\n  Cancelando ordens do cenário...")
    cancel_order(id_a, "PETR4", "1")
    cancel_order(id_b, "PETR4", "1")
    cancel_order(id_c, "PETR4", "1")
    time.sleep(0.3)


# ──────────────────────────────────────────────
# CENÁRIO: ordenação por preço crescente
# ──────────────────────────────────────────────
def test_price_ordering():
    print("=" * 60)
    print("CENÁRIO: Ordenação crescente de preço dentro do grupo")
    print("=" * 60)
    print("Enviando 3 ordens VALE3 Sell com preços diferentes (em ordem invertida):")
    print("  Ordem D (qty=444) → price=50.00")
    print("  Ordem E (qty=555) → price=45.00")
    print("  Ordem F (qty=666) → price=48.00")
    print()

    id_d = f"D-{str(uuid.uuid4())[:4]}"
    id_e = f"E-{str(uuid.uuid4())[:4]}"
    id_f = f"F-{str(uuid.uuid4())[:4]}"

    send_order(cl_ord_id=id_d, symbol="VALE3", side="2", quantity=444, price=50.00)
    time.sleep(0.3)
    send_order(cl_ord_id=id_e, symbol="VALE3", side="2", quantity=555, price=45.00)
    time.sleep(0.3)
    send_order(cl_ord_id=id_f, symbol="VALE3", side="2", quantity=666, price=48.00)
    time.sleep(0.3)

    orders = get_snapshot("após inserção D→E→F")

    relevant = [o for o in orders if o["quantity"] in (444, 555, 666) and o["symbol"] == "VALE3"]

    if len(relevant) >= 3:
        expected = [555, 666, 444]  # preço crescente: 45 → 48 → 50
        actual   = [o["quantity"] for o in relevant[:3]]
        passed   = actual == expected
        print(f"  Resultado esperado : {expected} (preços 45→48→50)")
        print(f"  Resultado recebido : {actual}")
        print(f"  {'✅ PASSOU' if passed else '❌ FALHOU'}")
    else:
        print(" Não foi possível validar — ordens não encontradas no snapshot")

    # Limpeza
    print("\n  Cancelando ordens do cenário...")
    cancel_order(id_d, "VALE3", "2")
    cancel_order(id_e, "VALE3", "2")
    cancel_order(id_f, "VALE3", "2")
    time.sleep(0.3)


# ──────────────────────────────────────────────
# SIMULAÇÃO aleatória contínua (modo original)
# ──────────────────────────────────────────────
def run_simulation():
    print("=" * 60)
    print("SIMULAÇÃO: Tráfego aleatório contínuo")
    print("=" * 60)
    active_orders = []

    while True:
        for _ in range(3):
            result = send_order()
            if result:
                active_orders.append(result)
            time.sleep(0.5)

        if active_orders and random.random() > 0.5:
            order = random.choice(active_orders)
            active_orders.remove(order)
            cancel_order(*order)
            time.sleep(0.5)

        get_snapshot()
        time.sleep(1)


# ──────────────────────────────────────────────
# MAIN
# ──────────────────────────────────────────────
if __name__ == "__main__":
    import sys

    mode = sys.argv[1] if len(sys.argv) > 1 else "test"

    if mode == "simulate":
        print("Iniciando simulação de tráfego aleatório...\n")
        run_simulation()
    else:
        print("Iniciando testes de cenário...\n")
        test_time_priority()
        print()
        test_price_ordering()
        print("\nTodos os cenários executados.")