# Distributed Bank Functional Tests

These tests verify the real WebStatus dashboard, Ocelot routes, and service health endpoints. They do not assume banking screens that do not exist in this repository.

## Install

```bash
python3 -m venv .venv
source .venv/bin/activate
pip install -r functional-tests/requirements.txt
```

## Run locally

```bash
export BASE_URL=http://localhost:8010
export WEBSTATUS_URL=http://localhost:8007
export HEALTH_URLS="http://localhost:8002/hc,http://localhost:8001/hc,http://localhost:8000/hc"
pytest -v functional-tests \
  --junitxml=TestResults/selenium-results.xml \
  --html=TestResults/selenium-report.html --self-contained-html
```

Chrome and Chromedriver must be installed and compatible. Chrome is started in headless mode by default. Set `HEADLESS=false` for a visible browser.

The suite requires running Docker Compose or Kubernetes services. Docker Compose must expose gateway port `8010`, WebStatus port `8007`, and direct service health ports `8002`, `8001`, and `8000`. It tests real `/Customers`, `/Accounts`, `/Transactions`, `/hc`, and `/healthchecks-ui` behavior; it does not assume an invented frontend.

Failures automatically create a PNG screenshot in `functional-tests/screenshots/`.
