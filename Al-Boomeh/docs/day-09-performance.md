# Day 9 — The Performance Hunt

## Part 0 — Full data and tools

### The data
| Table | Rows |
|---|---|
| Order | 300,000 |
| OrderLine | 1,348,301 |
| OrderStatusHistory | 1,421,588 |

The target was about 900,000 lines. My database has about 50% more.

### The tools
1. Request-duration log: `RequestLoggingMiddleware`.
2. EF Core SQL logging: on, at `Information`.
3. Actual execution plan: SSMS, `Ctrl+M`.
4. `SET STATISTICS IO ON`: logical reads in the Messages tab.

### How I measure time
One call that I throw away, then 10 calls. I write down the median.

### Setup fixes
- The first migration, `InitialBaseline`, was empty, so a clean clone could not build the database. I replaced all the migrations with one `InitialCreate`.
- I added `Microsoft.EntityFrameworkCore.Design` 8.0.0 to the API project, so `dotnet ef` works with `--startup-project Al-Boomeh`.
- The Seeder relied on column defaults from the old migrations. I added `MarketingAllowed` and `TimeZoneId` to its `DataTable`, and `BulkCopyTimeout = 300` to the `OrderStatusHistory` insert.

## Part 1 — Suspects

### My guess, before measuring
1. `GET /api/Orders?pageNumber=1&pageSize=20` — the Order table is big, and the query also reads data from other tables.
2. `GET /api/Orders/avg-order-value-last-month` — it calculates over a big table.
3. `GET /api/Customers/GetCustomers?pageNumber=1&pageSize=20` — for each customer, it counts the orders from another table, and reads the user id from another table.

### All read endpoints, median of 10 runs, slowest first

| # | Endpoint | Median (ms) | Status |
|---|---|---|---|
| 1 | `GET /api/Customers/13190/orders?pageNumber=1&pageSize=20` | 30,310 | 500 (timeout) |
| 2 | `GET /api/Stores/29/orders?pageNumber=1&pageSize=20` | 30,279 | 500 (timeout) |
| 3 | `GET /api/Products/by-category?categoryId=11&pageNumber=1&pageSize=20` | 30,247 | 500 (timeout) |
| 4 | `GET /api/Orders?pageNumber=1&pageSize=20` | 30,241 | 500 (timeout) |
| 5 | `GET /api/Products/top?storeId=29` | 30,201 | 500 (timeout) |
| 6 | `GET /api/Orders/avg-order-value-last-month` | 1,321 | 200 |
| 7 | `GET /api/Orders/count?storeId=29&status=5` | 1,040 | 200 |
| 8 | `GET /api/Orders/count-today` | 880 | 200 |
| 9 | `GET /api/Products/out-of-stock?storeid=29&pageNumber=1&pageSize=20` | 801 | 404 |
| 10 | `GET /api/Products/by-store?storeId=29&pageNumber=1&pageSize=20` | 558 | 200 |
| 11 | `GET /api/Customers/GetCustomers?pageNumber=1&pageSize=20` | 221 | 200 |
| 12 | `GET /api/Customers/count-by-status` | 115 | 200 |
| 13 | `GET /api/Orders/code/261225100084/lines` | 96 | 200 |
| 14 | `GET /api/Orders/76083/status-history` | 25 | 200 |
| 15 | `GET /api/Stores/by-status?status=1&pageNumber=1&pageSize=20` | 25 | 200 |
| 16 | `GET /api/Orders/code/261225100084` | 17 | 200 |
| 17 | `GET /api/Orders/76083/status` | 16 | 200 |
| 18 | `GET /api/Orders/lines/341980` | 15 | 200 |
| 19 | `GET /api/Orders/76083` | 14 | 200 |
| 20 | `GET /api/Customers?pageNumber=1&pageSize=20` | 14 | 200 |
| 21 | `GET /api/Customers/13190/addresses` | 12 | 200 |
| 22 | `GET /api/Customers/13190` | 11 | 200 |
| 23 | `GET /api/Stores/by-area?area=Lednerside&pageNumber=1&pageSize=20` | 9 | 200 |
| 24 | `GET /api/Addresses/19752` | 9 | 200 |
| 25 | `GET /api/Stores/count-by-status` | 9 | 200 |
| 26 | `GET /api/Stores/29` | 9 | 200 |
| 27 | `GET /api/Stores?pageNumber=1&pageSize=20` | 9 | 200 |
| 28 | `GET /api/Categories?pageNumber=1&pageSize=20` | 9 | 200 |
| 29 | `GET /api/Auth/me` | 9 | 200 |
| 30 | `GET /api/Products/23200` | 8 | 200 |
| 31 | `GET /api/Categories/11` | 8 | 200 |

- A 500 here is a timeout: the query ran longer than 30 seconds, every time.
- `out-of-stock` answered 404: store 29 has no products out of stock.
- Left out: endpoints that read only tables the Seeder does not fill (Extra, Driver, Voucher, Issue tables, FavStore, OrderFeedback, Analytics).

### Under load: 20 requests at the same time

The five slowest endpoints timed out with a single request, so I tested the four slowest endpoints that work.

| Endpoint | One request (median) | 20 at once (median) | Status with 20 |
|---|---|---|---|
| `GET /api/Orders/count?storeId=29&status=5` | 1,040 ms | 32,754 ms | 500 x20 (timeout) |
| `GET /api/Customers/GetCustomers?pageNumber=1&pageSize=20` | 221 ms | 30,896 ms | 500 x12, 200 x8 |
| `GET /api/Orders/avg-order-value-last-month` | 1,321 ms | 8,512 ms | 200 x20 |
| `GET /api/Products/by-store?storeId=29&pageNumber=1&pageSize=20` | 558 ms | 219 ms | 200 x20 |

`Orders/count` and `GetCustomers` got much worse: both work with one request, and time out with 20.

### Compared with my guess

| My guess | Rank alone | Under 20 requests |
|---|---|---|
| `Orders?page` | #4, timeout | — |
| `avg-order-value-last-month` | #6, 1,321 ms | 8,512 ms |
| `GetCustomers` | #11, 221 ms | timeout for 12 of 20 |

One of my three guesses was in the five slowest. I did not guess four of them:
- `GET /api/Customers/13190/orders`
- `GET /api/Stores/29/orders`
- `GET /api/Products/by-category`
- `GET /api/Products/top`

`GetCustomers` was fast alone, but it fell over under load. My feeling was not evidence: the numbers found four slow endpoints that I did not expect.