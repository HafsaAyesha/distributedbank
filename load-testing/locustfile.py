import os

from locust import HttpUser, between, task


class DistributedBankUser(HttpUser):
    wait_time = between(1, 3)

    def on_start(self):
        self.known_customer_id = os.getenv(
            "LOCUST_CUSTOMER_ID",
            "00000000-0000-0000-0000-000000000000",
        )
        self.known_account_id = os.getenv(
            "LOCUST_ACCOUNT_ID",
            "00000000-0000-0000-0000-000000000000",
        )

    @task(4)
    def get_gateway_transactions(self):
        with self.client.get("/Transactions", name="GET /Transactions", timeout=10, catch_response=True) as response:
            if response.status_code != 200:
                response.failure(f"Unexpected status {response.status_code}")

    @task(3)
    def get_known_account(self):
        with self.client.get(
            f"/Accounts/{self.known_account_id}",
            name="GET /Accounts/{id}",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code not in (200, 404):
                response.failure(f"Unexpected status {response.status_code}")

    @task(3)
    def get_known_customer(self):
        with self.client.get(
            f"/Customers/{self.known_customer_id}",
            name="GET /Customers/{id}",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code not in (200, 404):
                response.failure(f"Unexpected status {response.status_code}")

    @task(2)
    def get_transactions_for_account(self):
        with self.client.get(
            f"/Transactions/{self.known_account_id}",
            name="GET /Transactions/{accountId}",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code not in (200, 404):
                response.failure(f"Unexpected status {response.status_code}")

    @task(1)
    def get_transaction_filter(self):
        self.client.get(
            "/Transactions",
            name="GET /Transactions",
            timeout=10,
        )


class InterServiceWorkflowUser(HttpUser):
    """OPTIONAL: set known IDs generated outside Locust for safe workflow testing."""

    wait_time = between(2, 5)

    @task
    def get_account_and_transaction_views(self):
        account_id = os.getenv("LOCUST_ACCOUNT_ID")
        if not account_id:
            return
        with self.client.get(
            f"/Accounts/{account_id}",
            name="Workflow: account lookup",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code not in (200, 404):
                response.failure(f"Unexpected status {response.status_code}")

        self.client.get(
            f"/Transactions/{account_id}",
            name="Workflow: transaction lookup",
            timeout=10,
        )
