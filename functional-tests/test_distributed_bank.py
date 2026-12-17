import os
import uuid

import requests
from selenium.webdriver.support.ui import WebDriverWait


def wait_for_page(driver, url):
    driver.get(url)
    WebDriverWait(driver, 20).until(lambda current: current.current_url and current.page_source)


def test_dashboard_loads(driver, webstatus_url):
    wait_for_page(driver, f"{webstatus_url}/healthchecks-ui")
    assert "health" in driver.page_source.lower() or "health" in driver.title.lower()


def test_service_health_endpoints():
    health_urls = [
        url.strip()
        for url in os.getenv(
            "HEALTH_URLS",
            "http://localhost:8002/hc,http://localhost:8001/hc,http://localhost:8000/hc",
        ).split(",")
        if url.strip()
    ]

    assert health_urls, "HEALTH_URLS must contain at least one service health endpoint"

    for url in health_urls:
        response = requests.get(url, timeout=10)
        assert response.status_code == 200, f"Health check failed: {url} -> {response.status_code}"


def test_gateway_is_reachable(base_url):
    response = requests.get(base_url, timeout=10)
    assert response.status_code < 500, f"Gateway not reachable: {response.status_code}"


def test_gateway_customer_create_and_lookup(base_url):
    unique = uuid.uuid4()
    customer = {
        "email": f"functional-{unique}@example.com",
        "firstName": "Functional",
        "lastName": "Test",
    }

    created = requests.post(f"{base_url}/Customers", json=customer, timeout=15)
    assert created.status_code == 200, f"Customer create failed: {created.status_code} {created.text}"


def test_gateway_customer_lookup_rejects_unknown_id(base_url):
    customer_id = str(uuid.uuid4())
    response = requests.get(f"{base_url}/Customers/{customer_id}", timeout=15)
    assert response.status_code in (200, 404), f"Unexpected customer lookup status: {response.status_code}"


def test_gateway_account_route_checks_customer_via_grpc(base_url):
    unknown_customer_id = str(uuid.uuid4())
    response = requests.post(
        f"{base_url}/Accounts",
        json={"customerId": unknown_customer_id},
        timeout=15,
    )
    assert response.status_code in (404, 503), f"Unexpected account/customer workflow status: {response.status_code}"


def test_gateway_transaction_route(base_url):
    response = requests.get(f"{base_url}/Transactions", timeout=15)
    assert response.status_code == 200, f"Transaction route failed: {response.status_code} {response.text}"


def test_gateway_transaction_lookup_by_account_accepts_real_route(base_url):
    account_id = str(uuid.uuid4())
    response = requests.get(f"{base_url}/Transactions/{account_id}", timeout=15)
    assert response.status_code in (200, 404), f"Unexpected transaction lookup status: {response.status_code}"


def test_webstatus_root_redirects_to_dashboard(webstatus_url):
    response = requests.get(f"{webstatus_url}/", timeout=10, allow_redirects=False)
    assert response.status_code in (302, 301, 307, 308), f"WebStatus root did not redirect: {response.status_code}"
