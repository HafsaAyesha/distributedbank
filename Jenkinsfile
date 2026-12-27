pipeline {
    agent any

    options {
        // Code Fetch does the checkout, so skip the implicit one.
        skipDefaultCheckout(true)
    }

    parameters {
        string(name: 'DOCKERHUB_USERNAME', defaultValue: '', description: 'Docker Hub username; must match the dockerhub-credentials login. Leave empty to run only Code Fetch, Build and Unit Testing')
        string(name: 'IMAGE_TAG', defaultValue: 'latest', description: 'Tag used for build, push, Compose tests and Kubernetes. Prefer a unique tag per release')
        booleanParam(name: 'AUTO_CLEANUP', defaultValue: false, description: 'Run delayed cleanup after deployment')
        string(name: 'CLEANUP_DELAY_SECONDS', defaultValue: '3600', description: 'Delay before optional cleanup')
        string(name: 'KUBERNETES_BASE_URL', defaultValue: 'http://localhost:8010', description: 'Private Jenkins-reachable Ocelot gateway URL')
        string(name: 'KUBERNETES_WEBSTATUS_URL', defaultValue: 'http://localhost:8007', description: 'Private Jenkins-reachable WebStatus URL')
        string(name: 'KUBERNETES_HEALTH_URLS', defaultValue: 'http://localhost:8002/hc,http://localhost:8001/hc,http://localhost:8000/hc', description: 'Comma-separated Jenkins-reachable direct service /hc URLs')
    }

    environment {
        DOTNET_SDK_IMAGE = 'mcr.microsoft.com/dotnet/sdk:8.0'
        SOLUTION = 'src/SampleBank.sln'
        BUILD_CONFIGURATION = 'Release'
        // Home folder (NuGet cache) and passwd file for the SDK containers; created in Code Fetch.
        DOTNET_SDK_HOME = "${WORKSPACE}/.dotnet-home"
        DOTNET_SDK_ARGS = "-v ${WORKSPACE}/.dotnet-home/passwd:/etc/passwd:ro"
        DOTNET_NOLOGO = '1'
        DOTNET_CLI_TELEMETRY_OPTOUT = '1'
        DOCKERHUB_CREDENTIALS = 'dockerhub-credentials'
        BASE_URL = 'http://localhost:8010'
        WEBSTATUS_URL = 'http://localhost:8007'
        SELENIUM_REMOTE_URL = 'http://localhost:4444/wd/hub'
    }

    stages {
        stage('Code Fetch') {
            steps {
                script {
                    // Uses the repository and branch configured in the Jenkins job.
                    def scmVars = checkout scm
                    // BRANCH_NAME exists only in multibranch jobs; GIT_BRANCH is e.g. "origin/main".
                    def branch = env.BRANCH_NAME ?: scmVars.GIT_BRANCH?.replaceFirst('^origin/', '')
                    echo "Repository: ${scmVars.GIT_URL}"
                    echo "Branch:     ${branch}"
                    echo "Commit:     ${scmVars.GIT_COMMIT}"
                }
                sh 'git log -1 --oneline'
                // SDK containers run with the Jenkins UID, and .NET fails unless that UID has a writable home in /etc/passwd.
                sh '''
                    mkdir -p "$DOTNET_SDK_HOME"
                    echo "jenkins:x:$(id -u):$(id -g)::$DOTNET_SDK_HOME:/bin/sh" > "$DOTNET_SDK_HOME/passwd"
                '''
            }
            post {
                success { echo 'Code Fetch succeeded: source code checked out.' }
                failure { echo 'Code Fetch FAILED: check the repository URL, branch and credentials in the job.' }
            }
        }

        stage('Build Microservices') {
            agent {
                docker {
                    image "${DOTNET_SDK_IMAGE}"
                    args "${DOTNET_SDK_ARGS}"
                    reuseNode true
                }
            }
            steps {
                // The solution contains all six services, their libraries and the unit test projects.
                sh 'dotnet --version'
                sh 'dotnet restore "$SOLUTION"'
                sh 'dotnet build "$SOLUTION" --configuration "$BUILD_CONFIGURATION" --no-restore'
            }
            post {
                success { echo 'Build succeeded: Customer API, Customer gRPC, Account API, Transaction API, Ocelot Gateway, WebStatus.' }
                failure { echo 'Build FAILED: Unit Testing and all later stages are skipped.' }
            }
        }

        stage('Unit Testing') {
            steps {
                sh 'rm -f TestResults/*.trx TestResults/*.xml'
                script {
                    // Not a stage-level docker agent: "post" needs python3, which the SDK image does not have.
                    docker.image(env.DOTNET_SDK_IMAGE).inside(env.DOTNET_SDK_ARGS) {
                        // Run both projects even if the first fails, then fail the stage if either did.
                        sh '''
                            status=0
                            for name in Account Customer; do
                                dotnet test "src/Tests/$name.Tests/$name.Tests.csproj" \
                                    --configuration "$BUILD_CONFIGURATION" --no-build \
                                    --results-directory TestResults \
                                    --logger "trx;LogFileName=$name.Tests.trx" \
                                    --logger "console;verbosity=normal" \
                                    -- RunConfiguration.TreatNoTestsAsError=true || status=1
                            done
                            exit $status
                        '''
                    }
                }
            }
            post {
                always {
                    archiveArtifacts artifacts: 'TestResults/*.trx', allowEmptyArchive: true
                    sh 'python3 scripts/trx-to-junit.py TestResults/*.trx'
                    script {
                        def results = junit testResults: 'TestResults/*.xml'
                        echo "Unit tests: ${results.totalCount} total, ${results.passCount} passed, ${results.failCount} failed, ${results.skipCount} skipped"
                    }
                }
                success { echo 'Unit Testing succeeded.' }
                failure { echo 'Unit Testing FAILED: see the Test Result page and the archived TRX files.' }
            }
        }

        // Images, Compose tests and Kubernetes need credentials and a Docker Hub account.
        stage('Delivery') {
            when { expression { return params.DOCKERHUB_USERNAME?.trim() } }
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
                        sh '/var/lib/jenkins/venvs/distributedbank/bin/python -m pip install -r functional-tests/requirements.txt'
                        sh '''mkdir -p TestResults/functional
HEALTH_URLS="http://localhost:8002/hc,http://localhost:8001/hc,http://localhost:8000/hc" \\
/var/lib/jenkins/venvs/distributedbank/bin/python -m pytest -v functional-tests --junitxml=TestResults/functional/selenium-results.xml \\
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
                        sh '''set -euo pipefail

kubectl get secret distributed-bank-db -n distributed-bank
kubectl get secret distributed-bank-rabbitmq -n distributed-bank
kubectl get secret grafana-admin -n distributed-bank-monitoring

DOCKERHUB_USERNAME="${DOCKERHUB_USERNAME}" IMAGE_TAG="${IMAGE_TAG}" ./scripts/deploy-kubernetes.sh

kubectl apply -k monitoring/
'''
                    }
                }

                stage('Deployment Verification') {
                    steps {
                        sh '''set -e
kubectl get pods -n distributed-bank
kubectl rollout status deployment/account-api -n distributed-bank --timeout=300s
kubectl rollout status deployment/customer-api -n distributed-bank --timeout=300s
kubectl rollout status deployment/customer-grpc -n distributed-bank --timeout=300s
kubectl rollout status deployment/transaction-api -n distributed-bank --timeout=300s
kubectl rollout status deployment/ocelot-gateway -n distributed-bank --timeout=300s
kubectl rollout status deployment/webstatus -n distributed-bank --timeout=300s
'''
                    }
                }

                stage('Functional Testing Against Kubernetes') {
                    when {
                        expression {
                            return params.KUBERNETES_BASE_URL?.trim() &&
                                   params.KUBERNETES_WEBSTATUS_URL?.trim() &&
                                   params.KUBERNETES_HEALTH_URLS?.trim()
                        }
                    }
                    steps {
                        sh '/var/lib/jenkins/venvs/distributedbank/bin/python -m pip install -r functional-tests/requirements.txt'
                        sh '''#!/bin/bash
set -euo pipefail

mkdir -p .jenkins-port-forward-logs
pids=""

cleanup_forwards() {
    for pid in $pids; do
        kill "$pid" 2>/dev/null || true
    done
}
trap cleanup_forwards EXIT

start_forward() {
    name="$1"
    service="$2"
    port="$3"

    kubectl port-forward --address 127.0.0.1 \
      -n distributed-bank "service/$service" "$port:8080" \
      > ".jenkins-port-forward-logs/$name.log" 2>&1 &
    pids="$pids $!"
}

start_forward gateway ocelot-gateway 8010
start_forward webstatus webstatus 8007
start_forward account account-api 8002
start_forward customer customer-api 8001
start_forward transaction transaction-api 8000

wait_http() {
    url="$1"
    for attempt in $(seq 1 30); do
        if curl -fsS "$url" >/dev/null; then
            echo "Available: $url"
            return 0
        fi
        sleep 2
    done

    echo "Service did not become available: $url" >&2
    return 1
}

wait_http "${KUBERNETES_BASE_URL}/Transactions"
wait_http "${KUBERNETES_WEBSTATUS_URL}/healthchecks-ui"

IFS=',' read -ra HEALTH_ENDPOINTS <<< "${KUBERNETES_HEALTH_URLS}"
for endpoint in "${HEALTH_ENDPOINTS[@]}"; do
    wait_http "$endpoint"
done

mkdir -p TestResults/kubernetes-functional
BASE_URL="${KUBERNETES_BASE_URL}" \
WEBSTATUS_URL="${KUBERNETES_WEBSTATUS_URL}" \
HEALTH_URLS="${KUBERNETES_HEALTH_URLS}" \
/var/lib/jenkins/venvs/distributedbank/bin/python -m pytest -v functional-tests \
--junitxml=TestResults/kubernetes-functional/selenium-results.xml \
--html=TestResults/kubernetes-functional/selenium-report.html \
--self-contained-html
'''
                    }
                    post {
                        always {
                            junit allowEmptyResults: true, testResults: 'TestResults/kubernetes-functional/selenium-results.xml'
                            publishHTML(target: [allowMissing: true, alwaysLinkToLastBuild: true, keepAll: true,
                                reportDir: 'TestResults/kubernetes-functional', reportFiles: 'selenium-report.html',
                                reportName: 'Kubernetes Selenium Functional Report'])
                            archiveArtifacts artifacts: 'TestResults/kubernetes-functional/*,functional-tests/screenshots/*.png', allowEmptyArchive: true
                        }
                    }
                }

                stage('HPA Verification') {
                    steps {
                        sh '''set -e
kubectl get hpa account-api-hpa -n distributed-bank
kubectl get deployment account-api -n distributed-bank
'''
                    }
                }

                stage('Prometheus Grafana Monitoring') {
                    steps {
                        sh '''#!/bin/bash
set -euo pipefail

MONITORING_NS="distributed-bank-monitoring"

echo "===== CHECK MONITORING DEPLOYMENTS ====="
kubectl rollout status deployment/prometheus -n "$MONITORING_NS" --timeout=120s
kubectl rollout status deployment/grafana -n "$MONITORING_NS" --timeout=120s
kubectl rollout status deployment/kube-state-metrics -n "$MONITORING_NS" --timeout=120s

echo "===== CHECK DASHBOARD CONFIGURATION ====="
kubectl get configmap grafana-dashboards -n "$MONITORING_NS" -o json |
python3 -c 'import json,sys; d=json.load(sys.stdin); assert "Distributed Bank Infrastructure" in d["data"]["distributed-bank.json"]; print("Grafana dashboard configuration exists.")'

echo "===== START MONITORING PORT FORWARDS ====="
kubectl port-forward -n "$MONITORING_NS" service/prometheus 19090:9090 >/tmp/jenkins-prometheus.log 2>&1 &
PROM_PID=$!
kubectl port-forward -n "$MONITORING_NS" service/grafana 13000:3000 >/tmp/jenkins-grafana.log 2>&1 &
GRAF_PID=$!

cleanup_forwards() {
    kill "$PROM_PID" "$GRAF_PID" 2>/dev/null || true
}
trap cleanup_forwards EXIT

echo "===== WAIT FOR MONITORING SERVICES ====="
READY=false
for i in $(seq 1 30); do
    if curl -fsS http://127.0.0.1:19090/-/ready >/dev/null &&
       curl -fsS http://127.0.0.1:13000/api/health >/dev/null; then
        READY=true
        break
    fi
    sleep 2
done

if [ "$READY" != "true" ]; then
    echo "Prometheus or Grafana did not become ready."
    cat /tmp/jenkins-prometheus.log || true
    cat /tmp/jenkins-grafana.log || true
    exit 1
fi

check_metric() {
    local query="$1"
    local description="$2"
    echo "Checking: $description"
    curl -fsSG http://127.0.0.1:19090/api/v1/query \
        --data-urlencode "query=${query}" |
        python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["status"]=="success"; assert len(d["data"]["result"])>0, "No metric data returned"; print("Metric available:",len(d["data"]["result"]),"result(s)")'
}

echo "===== VERIFY PROMETHEUS METRICS ====="
check_metric 'container_cpu_usage_seconds_total{namespace="distributed-bank",container!=""}' "Application container CPU"
check_metric 'container_memory_working_set_bytes{namespace="distributed-bank",container!=""}' "Application container memory"
check_metric 'kube_pod_container_status_restarts_total{namespace="distributed-bank"}' "Container restart counts"
check_metric 'kube_pod_status_ready{namespace="distributed-bank",condition="true"}' "Kubernetes pod readiness"

echo "===== VERIFY GRAFANA HEALTH ====="
curl -fsS http://127.0.0.1:13000/api/health
echo
echo "Prometheus and Grafana monitoring verification PASSED."
'''
                    }
                }

                stage('Cleanup') {
                    when { expression { return params.AUTO_CLEANUP } }
                    steps {
                        sh '''set -e
DELAY_SECONDS="${CLEANUP_DELAY_SECONDS}" ./scripts/cleanup-kubernetes.sh
'''
                    }
                }


            }
        }
    }

    post {
        success { echo 'Distributed Bank pipeline succeeded.' }
        failure { echo 'Distributed Bank pipeline FAILED: see the first failed stage above.' }
        always { echo "Overall pipeline status: ${currentBuild.currentResult}" }
    }
}
