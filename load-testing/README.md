# Locust Workload Testing

Locust targets valid routes exposed by the Ocelot gateway. A customer ID is not returned by the current customer create DTO, so Locust does not invent a chained customer/account workflow.

## Install

```bash
python3 -m venv .venv
source .venv/bin/activate
pip install -r load-testing/requirements.txt
```

## Normal workload

```bash
locust -f load-testing/locustfile.py --host http://localhost:8010 \
  --users 10 --spawn-rate 2 --run-time 5m --headless \
  --csv TestResults/locust-normal
```

## Increased workload

```bash
locust -f load-testing/locustfile.py --host http://localhost:8010 \
  --users 50 --spawn-rate 5 --run-time 10m --headless \
  --csv TestResults/locust-increased
```

## Run against Minikube

```bash
minikube service ocelot-gateway -n distributed-bank --url
locust -f load-testing/locustfile.py --host <gateway-url> \
  --users 50 --spawn-rate 5 --run-time 10m --headless
```

Locust validates successful responses and rejects unexpected status codes. It does not fabricate performance data.

Optional existing IDs can be supplied:

```bash
LOCUST_ACCOUNT_ID=<known-account-guid> \
LOCUST_CUSTOMER_ID=<known-customer-guid> locust ...
```

Locust reports request count, failures, average, median, p95, and requests/second in the web UI and CSV/console output.
