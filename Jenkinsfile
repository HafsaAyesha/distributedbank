pipeline {
    agent any

    parameters {
        string(name: 'DOCKERHUB_USERNAME', defaultValue: '', description: 'Required. Docker Hub username; must match the dockerhub-credentials login')
        string(name: 'IMAGE_TAG', defaultValue: 'latest', description: 'Tag used for build, push, Compose tests and Kubernetes. Prefer a unique tag per release')
        string(name: 'MAC_MINIKUBE_HOST', defaultValue: '', description: 'SSH-reachable macOS Minikube host')
        string(name: 'MAC_MINIKUBE_USER', defaultValue: '', description: 'macOS SSH username')
        string(name: 'MAC_MINIKUBE_REPO', defaultValue: '/Users/you/distibutedbank', description: 'Repository path on macOS')
        booleanParam(name: 'AUTO_CLEANUP', defaultValue: false, description: 'Run delayed cleanup after deployment')
        string(name: 'CLEANUP_DELAY_SECONDS', defaultValue: '3600', description: 'Delay before optional cleanup')
        string(name: 'KUBERNETES_BASE_URL', defaultValue: '', description: 'Private Jenkins-reachable Ocelot gateway URL')
        string(name: 'KUBERNETES_WEBSTATUS_URL', defaultValue: '', description: 'Private Jenkins-reachable WebStatus URL')
        string(name: 'KUBERNETES_HEALTH_URLS', defaultValue: '', description: 'Comma-separated Jenkins-reachable direct service /hc URLs')
    }

    environment {
        DOCKERHUB_CREDENTIALS = 'dockerhub-credentials'
        MAC_SSH_CREDENTIALS = 'mac-minikube-ssh-key'
        DB_SECRET_CREDENTIALS = 'distributed-bank-db-secret'
        RABBITMQ_SECRET_CREDENTIALS = 'distributed-bank-rabbitmq-secret'
        GRAFANA_SECRET_CREDENTIALS = 'grafana-admin-secret'
        BASE_URL = 'http://localhost:8010'
        WEBSTATUS_URL = 'http://localhost:8007'
    }

    stages {
        stage('Validate Parameters') {
            steps {
                script {
                    if (!(params.DOCKERHUB_USERNAME ==~ /[a-z0-9]+/)) {
                        error('DOCKERHUB_USERNAME is required and must be a Docker Hub username (lowercase letters and digits).')
                    }
                    if (!(params.IMAGE_TAG ==~ /[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}/)) {
                        error("IMAGE_TAG is not a valid Docker tag: '${params.IMAGE_TAG}'")
                    }
                }
            }
        }

        stage('Code Fetch') {
            steps {
                checkout scm
            }
        }

        stage('Code Build') {
            steps {
                sh 'dotnet restore src/SampleBank.sln'
                sh 'dotnet build src/SampleBank.sln --configuration Release --no-restore'
            }
        }

        stage('Unit Testing') {
            steps {
                sh './scripts/dotnet-build.sh'
            }
            post {
                always {
                    junit allowEmptyResults: false, testResults: 'TestResults/*.xml'
                    archiveArtifacts artifacts: 'TestResults/*.trx,TestResults/*.xml', allowEmptyArchive: false
                }
            }
        }

        stage('Docker Image Creation') {
            steps {
                withCredentials([usernamePassword(credentialsId: env.DOCKERHUB_CREDENTIALS, usernameVariable: 'DH_USER', passwordVariable: 'DH_PASS')]) {
                    sh '''if [ "$DH_USER" != "$DOCKERHUB_USERNAME" ]; then
  echo "The dockerhub-credentials login does not match DOCKERHUB_USERNAME" >&2
  exit 1
fi'''
                    sh 'echo "$DH_PASS" | docker login -u "$DH_USER" --password-stdin'
                    sh 'docker build -f src/Services/Customer/Customer.API/Dockerfile -t "$DOCKERHUB_USERNAME/distributed-bank-customer-api:${IMAGE_TAG}" src'
                    sh 'docker build -f src/Services/Customer/Customer.GRPC/Dockerfile -t "$DOCKERHUB_USERNAME/distributed-bank-customer-grpc:${IMAGE_TAG}" src'
                    sh 'docker build -f src/Services/Account/Account.API/Dockerfile -t "$DOCKERHUB_USERNAME/distributed-bank-account-api:${IMAGE_TAG}" src'
                    sh 'docker build -f src/Services/Transaction/Transaction.API/Dockerfile -t "$DOCKERHUB_USERNAME/distributed-bank-transaction-api:${IMAGE_TAG}" src'
                    sh 'docker build -f src/ApiGateways/OcelotApiGateway/Dockerfile -t "$DOCKERHUB_USERNAME/distributed-bank-gateway:${IMAGE_TAG}" src'
                    sh 'docker build -f src/WebApps/WebStatus/Dockerfile -t "$DOCKERHUB_USERNAME/distributed-bank-webstatus:${IMAGE_TAG}" src'
                    sh 'docker push "$DOCKERHUB_USERNAME/distributed-bank-customer-api:${IMAGE_TAG}"'
                    sh 'docker push "$DOCKERHUB_USERNAME/distributed-bank-customer-grpc:${IMAGE_TAG}"'
                    sh 'docker push "$DOCKERHUB_USERNAME/distributed-bank-account-api:${IMAGE_TAG}"'
                    sh 'docker push "$DOCKERHUB_USERNAME/distributed-bank-transaction-api:${IMAGE_TAG}"'
                    sh 'docker push "$DOCKERHUB_USERNAME/distributed-bank-gateway:${IMAGE_TAG}"'
                    sh 'docker push "$DOCKERHUB_USERNAME/distributed-bank-webstatus:${IMAGE_TAG}"'
                }
            }
            post {
                always {
                    sh 'docker logout || true'
                }
            }
        }

        stage('Functional Testing') {
            steps {
                // Tests the images built above: Compose reads DOCKERHUB_USERNAME and IMAGE_TAG. --wait fails on any unhealthy service.
                sh 'docker compose -f src/docker-compose.yml -f src/docker-compose.override.yml up -d --no-build --wait --wait-timeout 900'
                sh 'python3 -m pip install --user -r functional-tests/requirements.txt'
                sh '''mkdir -p TestResults/functional
HEALTH_URLS="http://localhost:8002/hc,http://localhost:8001/hc,http://localhost:8000/hc" \\
pytest -v functional-tests --junitxml=TestResults/functional/selenium-results.xml \\
--html=TestResults/functional/selenium-report.html --self-contained-html'''
            }
            post {
                always {
                    sh 'docker compose -f src/docker-compose.yml -f src/docker-compose.override.yml down || true'
                    junit 'TestResults/functional/selenium-results.xml'
                    publishHTML(target: [allowMissing: false, alwaysLinkToLastBuild: true, keepAll: true,
                        reportDir: 'TestResults/functional', reportFiles: 'selenium-report.html',
                        reportName: 'Selenium Functional Report'])
                    archiveArtifacts artifacts: 'functional-tests/screenshots/*.png,TestResults/functional/*', allowEmptyArchive: true
                }
            }
        }

        stage('Kubernetes Deployment') {
            steps {
                script {
                    withCredentials([sshUserPrivateKey(credentialsId: env.MAC_SSH_CREDENTIALS, keyFileVariable: 'SSH_KEY', usernameVariable: 'SSH_USER')]) {
                        withCredentials([usernamePassword(credentialsId: env.DB_SECRET_CREDENTIALS, usernameVariable: 'DB_USER', passwordVariable: 'DB_PASS')]) {
                            withCredentials([usernamePassword(credentialsId: env.RABBITMQ_SECRET_CREDENTIALS, usernameVariable: 'RABBIT_USER', passwordVariable: 'RABBIT_PASS')]) {
                                withCredentials([string(credentialsId: env.GRAFANA_SECRET_CREDENTIALS, variable: 'GRAFANA_PASS')]) {
                                    sh '''set -e
REMOTE="${MAC_MINIKUBE_USER}@${MAC_MINIKUBE_HOST}"
ssh -i "$SSH_KEY" -o StrictHostKeyChecking=accept-new "$REMOTE" \\
  "cd ${MAC_MINIKUBE_REPO} && kubectl create namespace distributed-bank --dry-run=client -o yaml | kubectl apply -f - && kubectl create namespace distributed-bank-monitoring --dry-run=client -o yaml | kubectl apply -f - && kubectl -n distributed-bank create secret generic distributed-bank-db --from-literal=postgres-user=${DB_USER} --from-literal=postgres-password=${DB_PASS} --dry-run=client -o yaml | kubectl apply -f - && kubectl -n distributed-bank create secret generic distributed-bank-rabbitmq --from-literal=username=${RABBIT_USER} --from-literal=password=${RABBIT_PASS} --from-literal=host-address=amqp://${RABBIT_USER}:${RABBIT_PASS}@rabbitmq:5672 --dry-run=client -o yaml | kubectl apply -f - && kubectl -n distributed-bank-monitoring create secret generic grafana-admin --from-literal=password=${GRAFANA_PASS} --dry-run=client -o yaml | kubectl apply -f - && DOCKERHUB_USERNAME=${DOCKERHUB_USERNAME} IMAGE_TAG=${IMAGE_TAG} ./scripts/deploy-kubernetes.sh && kubectl apply -k monitoring/"
'''
                                }
                            }
                        }
                    }
                }
            }
        }

        stage('Deployment Verification') {
            steps {
                script {
                    withCredentials([sshUserPrivateKey(credentialsId: env.MAC_SSH_CREDENTIALS, keyFileVariable: 'SSH_KEY')]) {
                        sh '''set -e
REMOTE="${MAC_MINIKUBE_USER}@${MAC_MINIKUBE_HOST}"
ssh -i "$SSH_KEY" -o StrictHostKeyChecking=accept-new "$REMOTE" \\
  "cd ${MAC_MINIKUBE_REPO} && kubectl get pods -n distributed-bank && kubectl rollout status deployment/account-api -n distributed-bank --timeout=300s && kubectl rollout status deployment/customer-api -n distributed-bank --timeout=300s && kubectl rollout status deployment/customer-grpc -n distributed-bank --timeout=300s && kubectl rollout status deployment/transaction-api -n distributed-bank --timeout=300s && kubectl rollout status deployment/ocelot-gateway -n distributed-bank --timeout=300s && kubectl rollout status deployment/webstatus -n distributed-bank --timeout=300s"
'''
                    }
                }
            }
        }

        stage('Functional Testing Against Kubernetes') {
            when { expression { return params.KUBERNETES_BASE_URL?.trim() && params.KUBERNETES_WEBSTATUS_URL?.trim() && params.KUBERNETES_HEALTH_URLS?.trim() } }
            steps {
                sh 'python3 -m pip install --user -r functional-tests/requirements.txt'
                sh '''mkdir -p TestResults/kubernetes-functional
BASE_URL="${KUBERNETES_BASE_URL}" WEBSTATUS_URL="${KUBERNETES_WEBSTATUS_URL}" \
HEALTH_URLS="${KUBERNETES_HEALTH_URLS}" \
pytest -v functional-tests --junitxml=TestResults/kubernetes-functional/selenium-results.xml \
--html=TestResults/kubernetes-functional/selenium-report.html --self-contained-html'''
            }
            post {
                always {
                    junit allowEmptyResults: false, testResults: 'TestResults/kubernetes-functional/selenium-results.xml'
                    publishHTML(target: [allowMissing: true, alwaysLinkToLastBuild: true, keepAll: true,
                        reportDir: 'TestResults/kubernetes-functional', reportFiles: 'selenium-report.html',
                        reportName: 'Kubernetes Selenium Functional Report'])
                    archiveArtifacts artifacts: 'TestResults/kubernetes-functional/*,functional-tests/screenshots/*.png', allowEmptyArchive: true
                }
            }
        }

        stage('HPA Verification') {
            steps {
                script {
                    withCredentials([sshUserPrivateKey(credentialsId: env.MAC_SSH_CREDENTIALS, keyFileVariable: 'SSH_KEY')]) {
                        sh '''ssh -i "$SSH_KEY" -o StrictHostKeyChecking=accept-new "${MAC_MINIKUBE_USER}@${MAC_MINIKUBE_HOST}" "kubectl get hpa account-api-hpa -n distributed-bank && kubectl get deployment account-api -n distributed-bank"'''
                    }
                }
            }
        }

        stage('Prometheus Grafana Monitoring') {
            steps {
                script {
                    echo 'Monitoring manifests are applied in the Kubernetes Deployment stage.'
                }
            }
        }

        stage('Cleanup') {
            when { expression { return params.AUTO_CLEANUP } }
            steps {
                script {
                    withCredentials([sshUserPrivateKey(credentialsId: env.MAC_SSH_CREDENTIALS, keyFileVariable: 'SSH_KEY')]) {
                        sh '''ssh -i "$SSH_KEY" -o StrictHostKeyChecking=accept-new "${MAC_MINIKUBE_USER}@${MAC_MINIKUBE_HOST}" "cd ${MAC_MINIKUBE_REPO} && DELAY_SECONDS=${CLEANUP_DELAY_SECONDS} ./scripts/cleanup-kubernetes.sh"'''
                    }
                }
            }
        }
    }
}
