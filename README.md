# Distributed Bank

This project is a sample of microservices architecture with .NET 8. 

You can see the overall diagram below here;

![Sample Bank - Dotnet microservice architecture](https://i.postimg.cc/QtB4hWhD/Untitled-2024-09-23-1357-1.png)

## What's Included

### Customer Microservice
* **ASP.NET Core Web API** application and **gRPC Server** application
* **REST API** principles, **CRUD** operations
* Implementing **DDD, CQRS, and Clean Architecture** using best practices
* Build a highly performant inter-service **gRPC** communication
* Developing **CQRS using MediatR, FluentValidation, and AutoMapper** libraries
* **PostgreSQL database** connection and containerization
* Using **Entity Framework Core ORM** and auto migrate to SQL Server when application run
* **Swagger Open API** implementation

### Account Microservice
* **ASP.NET Core Web API** application
* **REST API** principles, **CRUD** operations
* Implementing **DDD, CQRS, and Clean Architecture** using best practices
* Publish Account's transactions using **MassTransit and RabbitMQ**
* Consume Customer **gRPC Service** for inter-service communication
* Developing **CQRS using MediatR, FluentValidation, and AutoMapper** libraries
* **PostgreSQL database** connection and containerization
* Using **Entity Framework Core ORM** and auto migrate to SQL Server when application run
* **Swagger Open API** implementation

### Transaction Microservice
* **ASP.NET Core Web API** application
* **REST API** principles, **CRUD** operations
* **Repository Pattern** Implementation
* Consume Account's transactions using **MassTransit and RabbitMQ**
* **MongoDB database** connection and containerization
* **Swagger Open API** implementation

### API Gateway(Ocelot) Microservice
- Implement **API Gateways with Ocelot**
- Sample microservices/containers to reroute through the API Gateways
- Run multiple different **API Gateway/BFF** container types

### Microservices Cross-Cutting Implementations
- Implementing **Centralized Distributed Logging with Elastic Stack (ELK); Elasticsearch, Logstash, Kibana and SeriLog** for Microservices
- Use the **HealthChecks** feature in back-end ASP.NET microservices

### Microservices Resilience Implementations
- Making Microservices more **resilient Use IHttpClientFactory** to implement resilient HTTP requests
- Implement **Retry and Circuit Breaker patterns** with exponential backoff with IHttpClientFactory and **Polly policies**

### Supporting Containers
- Use **Portainer** for Container lightweight management UI which allows you to easily manage your different Docker environments
- **pgAdmin PostgreSQL Tools** feature rich Open Source administration and development platform for PostgreSQL

### Docker Compose Setup
- Containerization of microservices
- Containerization of databases
- Override environment variables

## DevOps Implementation

The repository includes Docker Compose, Jenkins, Selenium, Kubernetes, Locust, Prometheus, Grafana, and recovery/rolling-update automation.

- [Jenkins setup](docs/JENKINS_SETUP.md)
- [Kubernetes setup](docs/KUBERNETES_SETUP.md)
- [Monitoring setup](docs/MONITORING_SETUP.md)
- [Performance evaluation plan](docs/PERFORMANCE_EVALUATION.md)
- [Locust workload](load-testing/README.md)
- [Functional Selenium tests](functional-tests/README.md)
- [Monitoring resources](monitoring/README.md)

### Docker-based .NET build and test

No native `dotnet` installation is required. The project uses the Microsoft .NET 8 SDK container on Intel macOS.

```bash
scripts/dotnet-build.sh
```

The script runs `dotnet restore`, a Release build, and all unit tests with TRX output in `TestResults/`. To run individual Docker commands:

```bash
docker run --rm --platform linux/amd64 \
  -v "$PWD:/src" -w /src \
  mcr.microsoft.com/dotnet/sdk:8.0 dotnet restore src/SampleBank.sln

docker run --rm --platform linux/amd64 \
  -v "$PWD:/src" -w /src \
  mcr.microsoft.com/dotnet/sdk:8.0 dotnet build src/SampleBank.sln --configuration Release --no-restore

docker run --rm --platform linux/amd64 \
  -v "$PWD:/src" -w /src \
  mcr.microsoft.com/dotnet/sdk:8.0 dotnet test src/SampleBank.sln --configuration Release --no-build --results-directory TestResults
```

### Local verification

```bash
docker compose -f src/docker-compose.yml -f src/docker-compose.override.yml config
kubectl kustomize kubernetes
kubectl apply --dry-run=client --validate=false -k kubernetes
kubectl kustomize monitoring
kubectl apply --dry-run=client --validate=false -k monitoring
python3 -m compileall -q functional-tests load-testing
bash -n scripts/test-pod-recovery.sh scripts/test-rolling-update.sh scripts/cleanup-kubernetes.sh
```

Kubernetes, HPA scaling, monitoring, recovery, and live Selenium/Locust execution require a live Minikube or Docker Compose runtime and are not claimed successful from YAML or static validation alone.

## Test coverage summary

- Unit tests cover Account validation and handlers, including deposits, withdrawals, insufficient balance, missing accounts, wrong customers, and account queries.
- Customer unit tests cover create/query handlers and validator boundaries.
- Selenium tests cover WebStatus loading, direct service health, gateway reachability, Customer/Account/Transaction routes, and the Account-to-Customer gRPC workflow.
- Locust tests validate response status and provide configurable normal and increased workloads.
