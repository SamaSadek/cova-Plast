# Cova Plast

Bilingual Razor Pages storefront for the Lyne collection. The production hostname is `cova-plast.com`. A fresh database starts with an empty catalog and a nationwide delivery fee of EGP 100. Checkout is off until the deployment provides its order token key and enables cash on delivery.

## Local development

For the Windows preview, open Docker Desktop and run `powershell -NoProfile -File .\Start-Preview.ps1` from the repository. Open the URL printed by the script, which defaults to [localhost:18080](http://localhost:18080/). Rerun the same command after restarting Docker or changing code. The preview keeps its database and cookie-signing keys in separate Docker volumes and generates local configuration in the ignored `.env.preview` file.

1. Start PostgreSQL. Set `ConnectionStrings:Store` with `dotnet user-secrets set --project src/Store.Web ConnectionStrings:Store "<local connection string>"`.
2. Trust the development HTTPS certificate with `dotnet dev-certs https --trust` and set `ASPNETCORE_ENVIRONMENT=Development`.
3. Run `dotnet run --project src/Store.Web -- --migrate`.
4. For a disposable local owner, set `Staff:Username`, `Staff:Password` and `Staff:ProvisionDevelopmentOwner=true` in user-secrets. Run `dotnet run --project src/Store.Web -- --provision-staff` in Development. Remove the provisioning password after use.
5. Run `dotnet run --project src/Store.Web -- --urls https://localhost:7048`. Sign in at `/StaffLogin` and open `/Admin`.
6. To exercise checkout, set `Store:CashOnDelivery` to `true` and `Store:OrderTokenKey` to 32 cryptographically random bytes encoded as Base64. Keep the key consistent across restarts and instances.

## Owner workflow

- **Statistics** summarizes all-time pending, delivered and cancelled orders, cash due and collected, and published variants awaiting a price. Preview orders appear in preview totals.
- **Edit products** creates products at 0 EGP. Publish a product to show it in the shop, then enter a positive price to make it purchasable when stock is available. Unpublishing hides it from shopping and preserves historical orders.
- **Delivery settings** changes the single nationwide fee. Checkout asks the shopper to review an updated quote if the fee changes. Earlier orders keep their saved fee.
- **Pages and contact** edits the English and Arabic About and Contact content. Save a draft to review the text, then publish to change the public pages. Leave the public email blank to show a placeholder.
- **Pending orders** lists new, confirmed, packed, and dispatched orders. Expand an order to see delivery details and items. Stock is allocated when checkout completes. Dispatch deducts it. Cancellation before dispatch releases the allocation.
- **Past orders** lists delivered and cancelled orders. Marking an order delivered leaves its cash due. Use **Record cash collected** after reconciling the full amount and enter your reference. Both order lists can search by order reference. **Revoke guest access** disables the shopper’s private status page.
- **Edit profile** changes your password using your current password. **Add admin** creates a separate preview staff sign-in. Only the owner can use it or edit the delivery fee.

### Field formats

| Field | Format |
| --- | --- |
| Staff sign-in | Use the username or email entered on **Add admin**, for example `store-staff` or `staff@example.invalid`. The preview owner uses the sign-in name supplied during setup. |
| New staff password | 8–128 characters for the dashboard forms. Include uppercase and lowercase letters, a digit, and a symbol. Use a separate password per person. |
| Product slug and SKU | Slug: 1–64 lowercase ASCII letters or digits separated by single hyphens, for example `lyne-chair-teal`. SKU: 1–64 uppercase ASCII letters, digits or hyphens, for example `LYNE-CHAIR-TEAL`. Each must be unique. They are set at creation. |
| Product text and photo | Enter English and Arabic names up to 120 characters each and descriptions up to 1,000 each. A photo is optional. Upload a JPEG, PNG, or WebP up to 10 MB and 16 megapixels. Select Replace product photo to update the cover later. |
| Price and nationwide fee | Enter EGP with up to two decimal places, for example `250.50` or `100`. A new product begins at `0`. |
| Stock | Opening stock is a non-negative whole number. Stock adjustment is a change, so `5` adds five and `-2` removes two. Available stock equals on-hand stock minus allocated stock. |
| Checkout | Quantity is 1–99 per item, subject to available stock. Name, Egyptian governorate, and city or village are required and limited to 120 characters each. Street/building details need 8–400 characters. Phone needs at least eight ASCII digits and is limited to 25 characters including separators. An optional email can be up to 254 characters. |
| Cash reconciliation | Enter a reference of up to 120 characters after delivery, such as an internal courier settlement reference. The store records the full order total as collected. |

### Shopper and contact workflow

Shoppers browse and check out as guests. The cart belongs to the current browser. Checkout reviews the amount before placing the order, then shows a reference and access to status in that browser. Order history keeps the prices and delivery fee recorded at placement. The store records cash on delivery and sends no payment requests.

The current Contact page displays published contact details and opens the shopper’s email app when a public address exists. It has no message submission or staff inbox. Order email is separate and requires SMTP configuration.

### Local checkout preview

Use a disposable database with `ASPNETCORE_ENVIRONMENT=Development`. The preview script imports the photographed Lyne chair, table and set choices at 0 EGP with no assumed opening stock. Older preview chair entries are moved into the chair listing with their existing inventory and prices. To exercise zero-price checkout, enter test stock for the intended SKU, enable both `Store:CashOnDelivery` and `Store:AllowUnpricedPreviewOrders`, and supply `Store:OrderTokenKey`. The delivery fee still applies. Keep notification settings empty in this preview.

For a new production catalog, apply migrations and run `docker compose run --rm web --seed-catalog` once. Importing again preserves saved prices, stock and publication status. Enter the approved price and available quantity per SKU in **Edit products**. Set stock represents separately fulfillable complete sets. Leave set stock at zero if the pieces draw from the same stock as individual chairs and tables.

Enter prices in EGP. For EGP 6,500.00, enter `6500.00`. Catalog prices include tax. Confirm whether the set has dedicated stock or shares chair and table stock before publishing it. Inventory currently tracks each SKU independently.

Uploaded covers are stored as WebP. Back up the Docker `store-photos` volume alongside PostgreSQL. For deployments outside Compose, set `Store__ProductPhotoDirectory` to a writable, persistent directory.

## Docker deployment

Supply `POSTGRES_USER`, `POSTGRES_PASSWORD`, and `STORE_CONNECTION_STRING` through the deployment environment. The Compose database hostname is `db`. To enable cash checkout, supply `STORE_CASH_ON_DELIVERY=true` and `STORE_ORDER_TOKEN_KEY`.

```sh
docker compose build web
docker compose up -d db
docker compose run --rm web --migrate
docker compose up -d web
```

Back up PostgreSQL, uploaded photos, and the Data Protection key volume. Point the registered domain at the deployment after the hosting target is chosen. Configure the reverse proxy to serve `https://cova-plast.com` over TLS and forward to the loopback-bound web process. Storefront and staff cookies require HTTPS.

To create the first production owner, run `dotnet /app/Store.Web.dll --provision-first-owner` once in the deployed image after migrating the database. Supply `Staff__Username` and `Staff__Password` as deployment secrets. Use a unique password of at least 14 characters that meets ASP.NET Identity complexity requirements. This command stops if an owner already exists. Remove the temporary provisioning secrets afterward and restore the usual migration command if you used a pre-deploy command. The owner can create additional staff accounts from **Add admin** in the admin panel.

Canonical URLs and the sitemap use `https://cova-plast.com` by default. Override it with `STORE_PUBLIC_ORIGIN` in Compose or `Store__PublicOrigin` for direct deployments. After the storefront is reachable over HTTPS, verify the domain in Google Search Console, submit `/sitemap.xml`, and inspect a product URL in each language.

Order and shipment emails queue in PostgreSQL. To enable delivery, supply a STARTTLS SMTP host, port and sender through `STORE_SMTP_HOST`, `STORE_SMTP_PORT`, and `STORE_SMTP_FROM`. Configure `STORE_SMTP_USERNAME` and `STORE_SMTP_PASSWORD` if required. SMTP delivery is at least once. An interrupted acknowledgement can cause a duplicate email.

## Verification

```sh
dotnet build src/Store.Web
dotnet test tests/Store.IntegrationTests
```

Set `STORE_TEST_POSTGRES` to a disposable PostgreSQL connection with schema creation permission for the checkout concurrency test. It uses synthetic records in an isolated schema.

`tests/Smoke-Store.ps1` exercises the HTTP workflows. Run it only against a disposable, seeded loopback instance with checkout enabled. Set the disposable owner credentials in `COVA_SMOKE_OWNER` and `COVA_SMOKE_PASSWORD`, then run `./tests/Smoke-Store.ps1 -BaseUrl http://localhost:<test-port>`. The script creates synthetic staff, catalog data and an order in that instance.

## Launch inputs

- Approved SKU codes, tax-inclusive prices, opening quantities, set composition and shared-stock policy. Table and set photography are still needed.
- Confirmed dispatch and delivery estimates. The current nationwide delivery fee starts at EGP 100. Cash on delivery is the only payment method.
- Support email and phone, cancellation and returns policy, applicable tax disclosure, and fulfillment ownership.
- Hosting and TLS endpoint, deployment database credentials, managed identity provider and recovery configuration, and notification service settings.

See [Requirements status](REQUIREMENTS_STATUS.md) for remaining dashboard and acceptance-test coverage.
