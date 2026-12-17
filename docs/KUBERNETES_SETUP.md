# Kubernetes Setup

## macOS 12 Intel / Minikube prerequisites

Install Docker Desktop and kubectl. If using Intel Mac:

```bash
brew install minikube kubectl
minikube start --driver=docker --cpus=4 --memory=8192
minikube addons enable metrics-server
kubectl get nodes
```

Docker secrets must be created on Kubernetes, not committed to Git:

```bash
kubectl create namespace distributed-bank
kubectl -n distributed-bank create secret generic distributed-bank-db \
  --from-literal=postgres-user=admin \
  --from-literal=postgres-password='<strong-local-password>'

kubectl -n distributed-bank create secret generic distributed-bank-rabbitmq \
  --from-literal=username=guest \
  --from-literal=password='<strong-local-password>' \
  --from-literal=host-address='amqp://guest:<strong-local-password>@rabbitmq:5672'
```

For Grafana:

```bash
kubectl create namespace distributed-bank-monitoring
kubectl -n distributed-bank-monitoring create secret generic grafana-admin \
  --from-literal=password='<strong-local-password>'
```

## Deploy

```bash
kubectl apply -k kubernetes
kubectl apply -k monitoring
kubectl get pods -n distributed-bank -w
```

Replace Docker Hub image placeholders before applying:

```bash
export DOCKERHUB_USERNAME='<dockerhub-user>'
export IMAGE_TAG='<published-tag>'
kubectl -n distributed-bank set image deployment/customer-api \
  customer-api=$DOCKERHUB_USERNAME/distributed-bank-customer-api:$IMAGE_TAG
kubectl -n distributed-bank set image deployment/customer-grpc \
  customer-grpc=$DOCKERHUB_USERNAME/distributed-bank-customer-grpc:$IMAGE_TAG
kubectl -n distributed-bank set image deployment/account-api \
  account-api=$DOCKERHUB_USERNAME/distributed-bank-account-api:$IMAGE_TAG
kubectl -n distributed-bank set image deployment/transaction-api \
  transaction-api=$DOCKERHUB_USERNAME/distributed-bank-transaction-api:$IMAGE_TAG
kubectl -n distributed-bank set image deployment/ocelot-gateway \
  ocelot-gateway=$DOCKERHUB_USERNAME/distributed-bank-gateway:$IMAGE_TAG
kubectl -n distributed-bank set image deployment/webstatus \
  webstatus=$DOCKERHUB_USERNAME/distributed-bank-webstatus:$IMAGE_TAG
```

## Access

```bash
minikube service ocelot-gateway -n distributed-bank --url
minikube service webstatus -n distributed-bank --url
kubectl port-forward -n distributed-bank service/ocelot-gateway 8010:8080
kubectl port-forward -n distributed-bank service/webstatus 8007:8080
```

The application uses `customer-grpc:8080` for gRPC and `rabbitmq:5672` for events. Pods do not use localhost.

## HPA

```bash
kubectl get hpa -n distributed-bank
kubectl get pods -n distributed-bank -w
kubectl top pods -n distributed-bank
```

Autoscaling is not successful until Metrics Server reports CPU and replicas change under observed load.

## Recovery and rolling update

```bash
./scripts/test-pod-recovery.sh
DEPLOYMENT=account-api IMAGE=<dockerhub-user>/distributed-bank-account-api:<new-tag> \
  APP_URL=http://<gateway>/Transactions ./scripts/test-rolling-update.sh
```

Jenkins publishes updated image tags. Never choose a new application version that was not built and pushed by the pipeline.

## Cleanup

```bash
DELAY_SECONDS=3600 ./scripts/cleanup-kubernetes.sh
```

PV deletion and database data removal are destructive. The script does not run during normal development or automatically by default.
