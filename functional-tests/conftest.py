import os
from pathlib import Path

import pytest
from selenium import webdriver
from selenium.webdriver.chrome.options import Options


@pytest.hookimpl(hookwrapper=True)
def pytest_runtest_makereport(item, call):
    outcome = yield
    report = outcome.get_result()
    setattr(item, f"rep_{report.when}", report)


@pytest.fixture(scope="session")
def base_url():
    return os.getenv("BASE_URL", "http://localhost:8010").rstrip("/")


@pytest.fixture(scope="session")
def webstatus_url():
    return os.getenv("WEBSTATUS_URL", "http://localhost:8007").rstrip("/")


@pytest.fixture
def driver(request):
    options = Options()
    if os.getenv("HEADLESS", "true").lower() == "true":
        options.add_argument("--headless=new")
    options.add_argument("--window-size=1440,900")
    options.add_argument("--no-sandbox")
    options.add_argument("--disable-dev-shm-usage")

    remote_url = os.getenv("SELENIUM_REMOTE_URL")
    if remote_url:
        browser = webdriver.Remote(command_executor=remote_url, options=options)
    else:
        browser = webdriver.Chrome(options=options)
    browser.set_page_load_timeout(30)

    yield browser

    if request.node.rep_call.failed:
        report_dir = Path(os.getenv("SELENIUM_SCREENSHOTS", "functional-tests/screenshots"))
        report_dir.mkdir(parents=True, exist_ok=True)
        browser.save_screenshot(str(report_dir / f"{request.node.name}.png"))

    browser.quit()
