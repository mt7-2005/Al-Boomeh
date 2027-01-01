# Day 9 — Incidents

## Hunt #1 — One request, many queries (N+1)

### 1. What I measured
The number of SQL queries of every endpoint that returns a list, with 20 rows and with 50 rows. I count the `Executed DbCommand` lines in the EF Core log, and leave out the outbox relay's queries.

### 2. What I expected
The page itself is one query. The count and other checks, like "does this customer exist", add a few more. The number of queries should not grow with the number of rows.

### 3. What I found

#### Endpoints that return a list

| Endpoint | Queries (20 rows) | Queries (50 rows) |
|---|---|---|
| `GET /api/Orders?pageNumber=1&pageSize=N` | 1 | 2 |
| `GET /api/Customers?pageNumber=1&pageSize=N` | 2 | 2 |
| `GET /api/Customers/GetCustomers?pageNumber=1&pageSize=N` | 2 | 2 |
| `GET /api/Customers/13190/orders?pageNumber=1&pageSize=N` | 3 | 3 |
| `GET /api/Stores?pageNumber=1&pageSize=N` | 2 | 1 |
| `GET /api/Stores/29/orders?pageNumber=1&pageSize=N` | 3 | 4 |
| `GET /api/Stores/by-status?status=1&pageNumber=1&pageSize=N` | 1 | 1 |
| `GET /api/Stores/by-area?area=Lednerside&pageNumber=1&pageSize=N` | 1 | 1 |
| `GET /api/Products/by-store?storeId=29&pageNumber=1&pageSize=N` | 1 | 1 |
| `GET /api/Products/by-category?categoryId=11&pageNumber=1&pageSize=N` | 2 | 2 |
| `GET /api/Products/out-of-stock?storeid=29&pageNumber=1&pageSize=N` | 2 | 2 |
| `GET /api/Categories?pageNumber=1&pageSize=N` | 1 | 1 (30 rows) |

#### Lists without pages
Two calls, with a different number of rows.

| Endpoint | Call 1 (rows → queries) | Call 2 (rows → queries) |
|---|---|---|
| `GET /api/Customers/{id}/addresses` | 1 → 2 | 1 → 2 |
| `GET /api/Orders/code/{code}/lines` | 8 → 4 | 4 → 4 |
| `GET /api/Orders/{id}/status-history` | 5 → 2 | 5 → 2 |

#### Endpoints without a list

| Endpoint | Queries |
|---|---|
| `GET /api/Orders/76083` (order details) | 1 |
| `GET /api/Products/top?storeId=29` (store dashboard) | 3 |

### 4. Why it was slow
No count grows with the rows, so I found no N+1. A difference of one query comes from SignalR's `UserConnections` heartbeat, which runs on its own and sometimes falls inside a call.

My app has no lazy loading, and it loads related rows in the same query. For example, the SQL of `GET /api/Customers/13190/orders` is one query: it reads the page of orders, and joins `OrderLine` and `OrderStatusHistory` with `LEFT JOIN`. No code runs a query inside a loop over the rows.

### 5. What I changed
Nothing. There was no N+1 to fix.

### 6. The numbers after
Not needed: no change.