# Known issues

## `GET /Accounts/{id}` always returns HTTP 500

**Status:** open. This is an application bug, not a deployment problem.

`GET /api/v1/Accounts/{id}` (and `GET /Accounts/{id}` through the gateway) fails for every ID, including existing accounts:

```
FluentValidation.ValidationException: Validation failed:
 -- CustomerId: Customer is required. Severity: Error
```

`AccountsController.GetById` sends `new AccountQuery { AccountId = id }`, but the validator requires `CustomerId` and `AccountQueryHandler` uses it to check who owns the account. The route has no customer ID to pass on.

A fix has to decide where the customer ID comes from, for example `GET /Accounts/{id}?customerId=...`. Removing the validation rule is not a fix: the lookup would then match no account, and dropping the ownership check would let any caller read any account.

Until then, check a balance in the database and an account's history with `GET /Transactions/{accountId}`.

## Database credentials in `appsettings.json`

The `appsettings.json` files of Customer.API, Customer.GRPC and Account.API contain `admin/admin1234`. These are only defaults. Environment variables override them, but only under the names the code reads:

| Service | Environment variable |
|---|---|
| Customer.API, Customer.GRPC | `ConnectionStrings__CustomerConnectionString` |
| Account.API | `ConnectionStrings__AccountConnectionString` |
| Transaction.API (MongoDB) | `DatabaseSettings__ConnectionString` |

Compose and Kubernetes used to set `DatabaseSettings__ConnectionString` on the PostgreSQL services too. The code ignores it there, so the Kubernetes Secret had no effect. Both now use the names above, with no code change.

Remaining risk: if the variable is missing or misspelled, the service silently falls back to the committed password. The smallest fix is to remove the `ConnectionStrings` section from the base `appsettings.json` files and keep it only in `appsettings.Development.json`.

PostgreSQL reads `POSTGRES_USER` and `POSTGRES_PASSWORD` only when its data directory is empty. Changing the Secret later does not change the password of an existing database; run `ALTER USER` as well.

## AutoMapper 13.0.1 security advisories

The build reports `NU1903` (high severity) for AutoMapper 13.0.1: GHSA-6vhm-j9h7-f9gh, GHSA-gpwp-5797-mjff and GHSA-rvv3-g6hj-g44x.
