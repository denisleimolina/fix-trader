import requests
import time
import random
import uuid

BASE_URL = "http://localhost:8082"
SYMBOLS = ["PETR4", "VALE3"]
SIDES = ["1", "2"]

def send_order():
    cl_ord_id = str(uuid.uuid4())[:8]
    symbol = random.choice(SYMBOLS)
    side = random.choice(SIDES)
    quantity = random.randint(1, 99999)
    price = round(random.uniform(10.0, 500.0), 2)

    payload = {
        "clOrdId": cl_ord_id,
        "symbol": symbol,
        "side": side,
        "quantity": quantity,
        "price": price
    }

    try:
        start = time.time()
        response = requests.post(f"{BASE_URL}/order", json=payload)
        end = time.time()
        print(f"[ORDER] Sent {cl_ord_id} | Status: {response.status_code} | Time: {(end-start)*1000:.2f}ms")
        return cl_ord_id, symbol, side
    except Exception as e:
        print(f"[ORDER] Error: {e}")
        return None


def cancel_order(cl_ord_id, symbol, side):
    try:
        start = time.time()
        response = requests.delete(f"{BASE_URL}/order/{cl_ord_id}?symbol={symbol}&side={side}")
        end = time.time()
        print(f"[CANCEL] Sent {cl_ord_id} | Status: {response.status_code} | Time: {(end-start)*1000:.2f}ms")
    except Exception as e:
        print(f"[CANCEL] Error: {e}")


def get_snapshot():
    try:
        response = requests.get(f"{BASE_URL}/snapshot")
        if response.status_code == 200:
            orders = response.json()
            print(f"[SNAPSHOT] Active orders count: {len(orders)}")
        else:
            print(f"[SNAPSHOT] Error: {response.status_code}")
    except Exception as e:
        print(f"[SNAPSHOT] Error: {e}")


if __name__ == "__main__":
    print("Starting Simulation...")
    active_orders = []

    while True:
        # Send 3 orders
        for _ in range(3):
            result = send_order()
            if result:
                active_orders.append(result)
            time.sleep(0.5)

        # Cancel one random order if any exist
        if active_orders and random.random() > 0.5:
            order = random.choice(active_orders)
            active_orders.remove(order)
            cancel_order(*order)
            time.sleep(0.5)

        # Show snapshot
        get_snapshot()
        time.sleep(1)