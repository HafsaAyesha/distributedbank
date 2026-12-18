# Jenkins Setup

## EC2 Jenkins prerequisites

- Java 17 or 21, Docker CLI and Docker daemon access.
- The Jenkins service account must be able to use Docker: `sudo usermod -aG docker jenkins && sudo systemctl restart jenkins`.
- Python 3, which converts TRX test results to JUnit XML.
- Jenkins plugins: Pipeline, Git, Docker Pipeline, JUnit and Credentials Binding. The delivery stages also need HTML Publisher and SSH Agent.
- Chrome/Chromedriver for Selenium (delivery stages only).
- No .NET SDK: build and unit tests run in `mcr.microsoft.com/dotnet/sdk:8.0`.
- Network access to Docker Hub and SSH/TCP access to the macOS Minikube host.

## Jenkins job

Create a **Pipeline** job:

- Definition: *Pipeline script from SCM*, SCM: *Git*
- Repository URL: `https://github.com/HafsaAyesha/distributedbank.git` (add credentials only if the repository is private)
- Branch specifier: `*/main`
- Script path: `Jenkinsfile`

Leave `DOCKERHUB_USERNAME` empty to run only Code Fetch, Build Microservices and Unit Testing. These three stages need no credentials.

## Jenkins credentials

The delivery stages need these. Create these Jenkins credential IDs:

| Credential ID | Type | Purpose |
|---|---|---|
| `dockerhub-credentials` | Username/password | Docker Hub login and push |
| `mac-minikube-ssh-key` | SSH private key | Jenkins connects to macOS |
| `distributed-bank-db-secret` | Username/password | PostgreSQL username/password |
| `distributed-bank-rabbitmq-secret` | Username/password | RabbitMQ username/password |
| `grafana-admin-secret` | Secret text | Grafana admin password |

## macOS SSH setup

The Mac must be reachable from EC2. Enable Remote Login, create a restricted Jenkins SSH user, and copy the Jenkins public key to `~/.ssh/authorized_keys`. Do not forward Jenkins SSH through public ports without firewall restrictions. Use a VPN or private network/VPC peering.

The SSH connection is intentionally used for `kubectl`, not for exposing the Kubernetes API publicly:

```bash
ssh -i <jenkins-key> <mac-user>@<private-or-vpn-mac-address>
kubectl get nodes
```

Set Jenkins parameters:

- `DOCKERHUB_USERNAME`: turns on the delivery stages. Must match the username in `dockerhub-credentials`; image creation fails otherwise.
- `MAC_MINIKUBE_HOST`
- `MAC_MINIKUBE_USER`
- `MAC_MINIKUBE_REPO`
- `IMAGE_TAG`: used for build, push, Compose tests and Kubernetes. Use a unique tag per release.
- `AUTO_CLEANUP=false`

The deploy stage runs `scripts/deploy-kubernetes.sh` from `MAC_MINIKUBE_REPO`, so that checkout must be at the same commit Jenkins is building.

The database, RabbitMQ and Grafana passwords are passed through a remote shell, a connection string and an AMQP URL. Use only letters and digits in them.

## Minikube network

Run this on the Mac:

```bash
minikube start --driver=docker --cpus=4 --memory=8192
minikube addons enable metrics-server
kubectl config view --flatten > ~/.kube/config
```

Jenkins' SSH user must run `kubectl` without sudo. Keep `~/.kube/config` private. The EC2 Jenkins host needs a gateway URL only if Jenkins performs Kubernetes functional tests; expose it through an SSH reverse tunnel or a private HTTP route, never the public Kubernetes API.

## Pipeline stages

1. **Code Fetch** checks out the configured branch and prints repository, branch and commit.
2. **Build Microservices** restores and builds `src/SampleBank.sln` (Release) in the .NET 8 SDK container.
3. **Unit Testing** runs `Account.Tests` and `Customer.Tests` in the same image and publishes the results, also when tests fail.
4. **Delivery** runs only when `DOCKERHUB_USERNAME` is set: image build/push, Docker Compose functional testing, Kubernetes deployment, rollout verification, HPA/monitoring checks, and optional delayed cleanup.

Jenkins archives the unit test TRX files and publishes their results, Selenium JUnit XML, Selenium HTML, and failure screenshots.
