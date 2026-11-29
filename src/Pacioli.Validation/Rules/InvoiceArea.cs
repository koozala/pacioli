namespace Pacioli.Validation.Rules;

/*
 * The part of the invoice that a finding is about. The user interface groups the
 * findings by this value. The order of the values is the order of the groups.
 *
 * The values follow the semantic model of EN 16931 (business groups BG-n and
 * business terms BT-n). See InvoiceAreaClassifier for the mapping.
 */
public enum InvoiceArea
{
    /* Number, dates, type, currency, references, notes (BT-1 to BT-26, BG-1 to BG-3). */
    General,

    /* Seller, seller address and contact, seller tax representative (BG-4 to BG-6, BG-11, BG-12). */
    Seller,

    /* Buyer, buyer address and contact, buyer reference (BG-7 to BG-9, BT-10). */
    Buyer,

    /* Delivery information, invoicing period, deliver-to address (BG-13 to BG-15). */
    Delivery,

    /* Payment instructions, payment terms, due date, payee (BG-10, BG-16 to BG-19, BT-9, BT-20). */
    Payment,

    /* Allowances and charges on document level (BG-20, BG-21). */
    AllowancesCharges,

    /* Document totals (BG-22, BT-106 to BT-115). */
    Totals,

    /* VAT breakdown and the rules of the VAT categories (BG-23). */
    Tax,

    /* Invoice lines (BG-25 to BG-32). */
    Lines,

    /* Additional supporting documents (BG-24). */
    Attachments,

    /* No part of the invoice is known, for example a finding of the PDF part. */
    Other
}
