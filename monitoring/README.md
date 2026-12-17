# Monitoring

This directory deploys Prometheus, kube-state-metrics, and Grafana in the `distributed-bank-monitoring` namespace.

```bash
kubectl create namespace distributed-bank-monitoring
kubectl -n distributed-bank-monitoring create secret generic grafana-admin \
  --from-literal=password='<strong-local-password>'
kubectl apply -k monitoring
```

## Access

```bash
kubectl port-forward -n distributed-bank-monitoring service/prometheus 9090:9090
kubectl port-forward -n distributed-bank-monitoring service/grafana 3000:3000
```

Prometheus: `http://localhost:9090`  
Grafana: `http://localhost:3000`

Prometheus collects container CPU/memory through cAdvisor discovery, deployment/pod metrics through kube-state-metrics, and pod annotations through Kubernetes pod discovery.

The application APIs do not expose Prometheus application metrics in the inspected source. Locust provides application throughput and response-time measurements instead of representing infrastructure metrics as application response metrics.
