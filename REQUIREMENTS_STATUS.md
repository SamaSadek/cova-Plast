# Requirements implementation map

Cova's production domain is cova-plast.com. This revision uses guest checkout and cash on delivery. The attached requirements specify the intended production behavior. The first pass prioritizes the confirmed commerce rules.

| Public value | Admin screen and permission | Stored value and effective time | Acceptance coverage |
| --- | --- | --- | --- |
| Variant price and publication | Catalog, staff | ProductVariants.Price and Products.Published, effective immediately. Zero is a placeholder. | A05, A11 |
| Delivery fee | Delivery and checkout, owner | NationwideDelivery.Fee, effective on the next quote and reconfirmed before confirmation. | A07 |
| Fulfillment and cash status | Orders, staff | Orders.Status, Orders.Payment and cash collection attribution, effective at commit. | A08, A14 |
| About and public contact copy | Pages and contact, staff | ContentRevisions, effective on publish. The public email is stored separately from staff identity. | A04, A13 |
| Product details, imagery, promotions, appearance and policies | Catalog, Media, Prices and offers, Pages and appearance | Remaining dashboard and publication workflows | A03, A04, A06, A09 |
| Staff identities and invitations | Team, owner | Managed authentication and invitation workflows pending | A01, A02 |
| Language and checkout behavior | Store settings, owner | Existing language cookie and protected cart. The checkout language switch posts the current inputs to the same page. Full validation localization and mobile acceptance remain pending. | A10, A12 |

Previously placed orders retain their saved fee and price. Existing orders whose stock was deducted at placement keep that inventory treatment. The migration adds a flag so new orders can use dispatch-time deduction.

## Acceptance covered in this increment

- PostgreSQL integration verifies one allocation for competing orders, checkout retries, a price change, placeholder rejection, delivery fee requoting, cancellation release, dispatch stock deduction, and one cash record on repeated reconciliation.
- PostgreSQL integration verifies a contact draft remains private until published.
- A07, A08 and A11 are partially covered. Full bundle checkout, refunds and duplicated product variants still require implementation.
- Remaining launch work includes managed staff sign-in, invitations and MFA, richer catalog editing, media uploads, product options, bundles, discounts, return inspection and refunds, CMS revision restoration, policy pages, and mobile accessibility checks.
