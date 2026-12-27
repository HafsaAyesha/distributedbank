import os
from locust import HttpUser, between, task


class DistributedBankUser(HttpUser):
    wait_time = between(0.2, 0.5)

    def on_start(self):
        self.known_customer_id = os.getenv(
            "LOCUST_CUSTOMER_ID",
            "00000000-0000-0000-0000-000000000000",
        )
        self.known_account_id = os.getenv(
            "LOCUST_ACCOUNT_ID",
            "00000000-0000-0000-0000-000000000000",
        )

    @task(8)
    def safe_account_request(self):
        with self.client.post(
            "/Accounts",
            json={"customerId": self.known_customer_id},
            name="POST /Accounts (expected 404)",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code == 404:
                response.success()
            else:
                response.failure(
                    f"Expected 404 for nonexistent customer, got {response.status_code}"
                )

    @task(2)
    def get_customer(self):
        with self.client.get(
            f"/Customers/{self.known_customer_id}",
            name="GET /Customers/{id}",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code in (200, 404):
                response.success()
            else:
                response.failure(
                    f"Expected 200 or 404, got {response.status_code}"
                )

    @task(2)
    def get_transactions(self):
        with self.client.get(
            "/Transactions",
            name="GET /Transactions",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code == 200:
                response.success()
            else:
                response.failure(
                    f"Expected 200, got {response.status_code}"
                )

    @task(1)
    def get_transactions_for_account(self):
        with self.client.get(
            f"/Transactions/{self.known_account_id}",
            name="GET /Transactions/{accountId}",
            timeout=10,
            catch_response=True,
        ) as response:
            if response.status_code in (200, 404):
                response.success()
            else:
                response.failure(
                    f"Expected 200 or 404, got {response.status_code}"
                )
