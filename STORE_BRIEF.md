Store name: Cova Plast
What we sell: so far, a single set of chairs and a table sold either separately or as a set. I shall provide you with photos of them when you need
Target customer: Egypt residenats who want a chic, comfortable and strong plastic set that elevates any place
Country, currency, and storefront language(s): Egypt, EGP, the website should be in english and a toggle button to change it to Arabic
Domain: yet to be bought (will be cova-plast.com)
Brand colors, logo, and visual references: 
    Brand Colors: ![alt text](image-1.png)
    logo:![alt text](image.png)
    visual refrences: Our first set is full of interchanging lines.I want it to feel modern , geometric and for kinda thick lines to be a part of the design
Product options that change the SKU, price, or stock: none
Are items stocked, made to order, or both? items are stocked
Can a customer buy an out-of-stock item? No
Are displayed prices tax-inclusive? What rules has the merchant approved? yes the displayed prices are tax included

Delivery areas and fee for each: yet to be determined
What happens outside those areas? yet to be determined
Estimated delivery time: 5-7 days pr yet to be determined
Payment methods the business accepts: Cash and visa is yet to b edetermined
Approved online payment provider: yet to be known

Customer support email and phone: yet to be added
Cancellation, return, and refund terms: yet to be determined
Who processes orders and updates delivery status? yet to be determined

general notes: The website should have anaimations and transitions. example: you scroll down so the chair gets revolved and another information apperas. you get to enlargen the chair, rotate it and so on. 

structure:
    Store/
    src/
        Store.Web/
        Pages/                    Customer-facing pages
        Areas/Admin/Pages/        Staff-only pages
        Features/
            Catalog/                Products, variants, images, search
            Cart/                   Guest carts and cart changes
            Checkout/               Quotes, order creation, stock reservation
            Orders/                 Order history, cancellation, fulfillment
            Payments/               Provider integration and verified callbacks
            Shipping/               Delivery areas and fees
            Notifications/          Confirmation and shipping emails
        Data/                     EF Core context, mappings, migrations
        Infrastructure/           Email, storage, background processing
        wwwroot/                  CSS, JavaScript, brand assets
    tests/
        Store.UnitTests/
        Store.IntegrationTests/
        Store.BrowserTests/
    STORE_BRIEF.md
    ARCHITECTURE.md
    README.md
    compose.yaml
    Dockerfile
    #a page calls a service that owns the business operation.

Database schema:
    | Tables | Important fields and rules |
    |---|---|
    | `Categories`, `Products` | Category, name, unique slug, description, publication status. Archive products that have appeared in orders. |
    | `ProductVariants` | Product ID, unique SKU, option values, price, on-hand quantity, reserved quantity, active status. Even a product with no visible options gets one default variant. |
    | `ProductImages` | Product ID, optional variant ID, storage key, alt text, sort order. A variant-specific image can override the product image. |
    | `ShippingZones`, `ShippingRates` | Supported country and area, active status, delivery fee, delivery estimate. Use a selectable area at checkout so fee calculation is deterministic. |
    | `Carts`, `CartItems` | Guest cart identifier, expiry, variant ID, quantity. Unique constraint on `(cart_id, variant_id)`. |
    | `Orders` | Internal ID, unique order number, unique checkout request key, contact and address snapshot, currency, subtotal, tax, shipping, total, order status, payment status, fulfillment status, timestamps. |
    | `OrderItems` | Order ID, variant ID, purchased SKU, product name and options snapshot, unit price, quantity, line total. Old receipts use these saved values. |
    | `InventoryReservations` | Order ID, variant ID, quantity, expiry, state. A reservation must be consumed or released exactly once. |
    | `Payments`, `PaymentEvents`, `Refunds` | Order ID, provider, provider references, amount, currency, status. Record each payment attempt. Deduplicate callbacks using the provider’s documented event identity or a stable equivalent. |
    | `Shipments` | Order ID, carrier, tracking reference, shipped and delivered timestamps. |
    | `OutboxMessages` | Event type, order ID, deduplication key, retry count, next attempt, sent time. A background worker uses this to send email reliably after the order is committed. |
    | Identity tables, `AdminAuditLog` | Staff users and roles, plus who changed a price, stock quantity, order status, or refund and when. |

rules to implement in the db and backend:
    Money: Store EGP amounts as integer minor units. 650000 represents EGP 6,500.00. Define rounding once and test  it.
    Stock: Require on_hand >= 0, reserved >= 0, and reserved <= on_hand. Reserve only when enough stock is available, using an atomic database operation. A prior “stock available” read alone cannot guarantee this.
    Historical accuracy: Changing the product price tomorrow must never change yesterday’s invoice. Snapshot the purchased values and delivery address when placing the order.
    Identity: An order number is a reference customers can quote to support. Give guest order-status pages a separate high-entropy, revocable access token and store its hash.
    Indexes: Add unique indexes on SKU, product slug, order number, and checkout request key. Index the columns actually used by the order dashboard, reservation-expiry worker, and email worker.
    Migrations: Commit reviewed EF migrations. Apply them as a controlled deployment step. Keep production data when the schema changes. 

backend imp order: 
    Operation	What the server must do
    Browse and search	Return published products, paginate results, and expose only active variants.
    Add or update a cart item	Accept a variant ID and quantity. Look up current price and availability in the database. Associate the cart with its owner through a protected guest cookie.
    Quote checkout	Validate the address and delivery area. Recalculate products, shipping, approved taxes, and total. Show the customer the complete amount.
    Place an order	Revalidate the quote. If price or shipping changed, show the updated total for confirmation. In one database transaction, reserve the stock and create the order and its lines. Repeating the same checkout request returns the existing order.
    Start online payment	Create the provider payment attempt from the stored order total. Save a reference. Handle a timeout without blindly creating a second charge. Redirect to hosted checkout.
    Receive a payment callback	Verify the provider’s signature and match the merchant reference, amount, currency, and payment outcome. Process duplicate notifications safely. Paymob documents its transaction callback fields and HMAC workflow. developers.paymob.com
    Finalize an order	For a confirmed online payment, consume its reservation and queue the confirmation email. For cash on delivery, commit the stock and record payment as due on delivery.
    Handle incomplete payments	Expire unpaid reservations, reconcile uncertain provider results, and surface late payments for review if stock has already been released.
    Fulfill, cancel, or refund	Restrict actions to authorized staff. Track payment and shipping independently. Restock according to what physically happened to the goods.


    One detail worth getting right: A customer can successfully pay and close the browser before it returns to your website. Their order must still become paid. Conversely, loading a “thank you” URL cannot prove payment. The server-side provider confirmation and reconciliation flow must handle both cases.