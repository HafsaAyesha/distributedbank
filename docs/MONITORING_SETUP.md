# Prometheus and Grafana Setup

## Deploy

```bash
kubectl create namespace distributed-bank-monitoring
kubectl apply -k monitoring
kubectl get pods -n distributed-bank-monitoring
```

Create Grafana credentials before deployment:

```bash
kubectl -n distributed-bank-monitoring create secret generic grafana-admin \
  --from-literal=password='<strong-local-password>'
```

## Access

```bash
kubectl port-forward -n distributed-bank-monitoring service/prometheus 9090:9090
kubectl port-forward -n distributed-bank-monitoring service/grafana 3000:3000
```

Open `http://localhost:9090` and `http://localhost:3000`.

## Metrics

The setup includes:

- kube-state-metrics for deployment replica counts and pod restart counts.
- Kubernetes cadvisor discovery for container CPU and memory.
- Kubernetes pod discovery for annotated exporters.
- Grafana Prometheus data source provisioning.

The existing ASP.NET APIs do not appear to expose a Prometheus/OpenMetrics endpoint. This setup therefore measures infrastructure/container metrics only. Application request throughput and response time should not be presented as Prometheus application metrics; Locust provides those values externally.

## Screenshot placeholders

- ![Prometheus targets](screenshots/prometheus-targets-placeholder.png)
- ![Grafana CPU and memory](screenshots/grafana-resource-placeholder.png)
- ![Grafana replicas and restarts](screenshots/grafana-workloads-placeholder.png)
