# Store architecture

Store.Web is the single deployable application. Customer requests enter through Razor Pages and staff requests through the Admin area. Features own catalog, cart, shipping, checkout and order operations. Data contains the PostgreSQL EF Core model and deployment migrations.

The protected guest cart cookie contains the cart identifier. Review creates a short-lived protected confirmation containing a request key and a fingerprint of the quote and delivery details. Checkout locks the cart, nationwide fee and catalog rows, recalculates the quote, and allocates inventory. Order creation, line snapshots, and cart clearing commit together. The cart lock and unique request key make a repeat submission return the original order.

Staff enter prices and delivery fees in EGP. The application validates up to two decimal places and converts the amount to integer minor units for storage and exact arithmetic. The order number serves as a customer support reference. The status page requires a separate token in a secure cookie. Its hash is stored with the order and staff can revoke it.

Cash orders start placed and due on delivery. Staff confirm, pack, dispatch and mark delivered. Dispatch consumes the allocation and deducts on-hand stock. Cancellation before dispatch releases the allocation. Cash collection is a separate recorded action. Row locks serialize order changes. Staff updates commit with their audit entries.

Order placement and shipment transitions also enqueue notification messages in the transaction. The SMTP worker claims due rows using PostgreSQL row locks, records sent timestamps and backs off on errors. Email delivery is at least once.

Apply EF migrations deliberately with `--migrate`. The web process serves requests without changing the schema. Supply secrets with user-secrets or deployment environment configuration. Terminate HTTPS at the reverse proxy and persist Data Protection keys.

