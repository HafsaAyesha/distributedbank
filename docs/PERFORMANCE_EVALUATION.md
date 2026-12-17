# Performance Evaluation

No performance measurements are fabricated here. Capture blank fields only until experiments are executed.

## Experiment setup

1. Ensure Minikube Metrics Server, HPA, and the Account deployment are running.
2. Set `LOCUST_ACCOUNT_ID` and `LOCUST_CUSTOMER_ID` to known valid IDs only if they exist.
3. Start Locust against the Ocelot NodePort or port-forwarded gateway.
4. Record Locust, `kubectl top`, and HPA/pod output for each run.

## Scenarios

| Scenario | Replicas | Users | Spawn rate | Duration | Requests | Failures | Avg ms | Median ms | p95 ms | RPS | Peak CPU | Peak memory |
|---|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Normal workload, one replica | 1 | 10 | 2/s | 5 min | | | | | | | | |
| Increased workload, before scaling | 1 | 50 | 5/s | 10 min | | | | | | | | |
| Increased workload, after HPA scaling | 2-3 observed | 50 | 5/s | 10 min | | | | | | | | |

## Capture commands

```bash
locust -f load-testing/locustfile.py --host http://localhost:8010 \
  --users 50 --spawn-rate 5 --run-time 10m --headless --csv TestResults/locust

kubectl top pods -n distributed-bank
kubectl get hpa -n distributed-bank
kubectl get pods -n distributed-bank -w
kubectl get deploy -n distributed-bank
```

## HPA and bottleneck analysis

Compare CPU, replicas, p95 latency, throughput, and failures between scenarios. Suspect database or gRPC/RabbitMQ bottlenecks when application CPU stays low but latency and failures rise. Suspect application saturation when account CPU approaches or remains above the 50% HPA target.

Possible optimizations include connection pooling, gRPC timeouts, RabbitMQ publisher configuration, database indexes, caching, and tuning requests/limits. Apply one change at a time and repeat the experiment.

## Screenshot placeholders

- ![Locust normal load](screenshots/locust-normal-placeholder.png)
- ![HPA scale-up](screenshots/hpa-scale-placeholder.png)
- ![Grafana resource panel](screenshots/grafana-resource-placeholder.png)
