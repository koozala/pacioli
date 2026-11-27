using System.Globalization;
using System.Xml;

namespace Pacioli.Validation.Xml;

/*
 * The arithmetic check of the XML part. XMLValidator.checkArithmetics in Mustang.
 *
 * Mustang reads the invoice with its importer, calculates the payable amount again
 * (TransactionCalculator, LineCalculator), and gives a warning if the amount is not
 * equal to the amount in the XML. It then checks the totals of the sub-invoice lines.
 *
 * This class does the same calculation directly on the XML. It reads CII (ZUGFeRD 1 and
 * ZUGFeRD 2 / Factur-X) and UBL. The steps follow the classes of Mustang:
 *
 *   line net amount  = round2(quantity * net price / basis quantity - round2(line allowances - line charges))
 *   tax basis        = round2(sum of the line net amounts + round2(charges) - round2(allowances))
 *   VAT per category = sum of (basis * rate / 100), rounded per category and rate
 *   grand total      = tax basis + sum of the rounded VAT amounts
 *   payable amount   = grand total - round2(prepaid amount) + rounding amount
 *
 * Only a line without a status code, or with the status DETAIL, counts. A GROUP line and
 * an INFORMATION line do not count.
 */
internal static class ArithmeticCheck
{
    public static void Run(XmlDocument document, FindingCollector collector)
    {
        XmlElement? root = document.DocumentElement;

        if (root == null)
        {
            return;
        }

        Transaction? transaction = root.LocalName switch
        {
            "CrossIndustryInvoice" or "CrossIndustryDocument" => ReadCii(root),
            "Invoice" or "CreditNote" => ReadUbl(root),
            _ => null
        };

        if (transaction == null)
        {
            return;
        }

        CheckPayableAmount(transaction, collector);
        CheckSubInvoiceLines(transaction, collector);
    }

    private static void CheckPayableAmount(Transaction transaction, FindingCollector collector)
    {
        decimal? expected = transaction.DuePayableAmount ?? transaction.GrandTotalAmount;

        /* Mustang calculates only an invoice with lines, for example not a MINIMUM invoice. */
        if (expected == null || transaction.Lines.Count == 0)
        {
            return;
        }

        decimal lineTotal = transaction.Lines.Where(line => line.IsCalculationRelevant).Sum(line => line.NetAmount);
        decimal chargeTotal = Round2(transaction.Charges.Sum(charge => charge.RoundedAmount));
        decimal allowanceTotal = Round2(transaction.Allowances.Sum(allowance => allowance.RoundedAmount));
        decimal taxBasis = Round2(lineTotal + chargeTotal - allowanceTotal);

        var groups = new List<VatGroup>();

        foreach (Line line in transaction.Lines.Where(line => line.IsCalculationRelevant))
        {
            decimal percent = line.TaxPercent ?? 0m;
            Group(groups, line.TaxCategory, percent).Add(line.NetAmount, line.NetAmount * percent / 100m);
        }

        foreach (AllowanceCharge charge in transaction.Charges.Where(charge => charge.TaxPercent != null))
        {
            decimal percent = charge.TaxPercent!.Value;
            Group(groups, charge.TaxCategory ?? "S", percent).Add(charge.RoundedAmount, charge.RoundedAmount * percent / 100m);
        }

        foreach (AllowanceCharge allowance in transaction.Allowances.Where(allowance => allowance.TaxPercent != null))
        {
            decimal percent = allowance.TaxPercent!.Value;
            Group(groups, allowance.TaxCategory ?? "S", percent).Add(-allowance.RoundedAmount, -allowance.RoundedAmount * percent / 100m);
        }

        decimal grandTotal = taxBasis + groups.Sum(group => Round2(group.Tax));
        decimal duePayable = grandTotal - Round2(transaction.PrepaidAmount ?? 0m) + (transaction.RoundingAmount ?? 0m);

        if (Round2(duePayable) != Round2(expected.Value))
        {
            string positions = string.Join(" + ", transaction.Lines
                .Where(line => line.IsCalculationRelevant)
                .Select(line => Format(line.NetAmount)));

            collector.AddWithoutStop(new ValidationFinding(Severity.Warning,
                $"Arithmetical issue: Payable total in XML is {Format(Round2(expected.Value))}, but calculated total is {Format(duePayable)}"
                + $" with tax basis {Format(taxBasis)} and with positions {Format(lineTotal)} = {positions}")
            {
                Section = SectionCodes.Arithmetic,
                Part = ValidationPart.FacturX
            });
        }
    }

    /*
     * The net amount of a GROUP line must be equal to the sum of its DETAIL children and
     * GROUP children. XMLValidator.checkSubInvoiceLineHierarchy in Mustang.
     */
    private static void CheckSubInvoiceLines(Transaction transaction, FindingCollector collector)
    {
        if (!transaction.Lines.Any(line => line.StatusCode != null))
        {
            return;
        }

        foreach (Line group in transaction.Lines.Where(line => line.StatusCode == "GROUP" && line.Id != null))
        {
            decimal childSum = transaction.Lines
                .Where(child => child.ParentId == group.Id && child.StatusCode is "DETAIL" or "GROUP")
                .Sum(child => child.NetAmount);

            if (childSum != group.NetAmount)
            {
                collector.AddWithoutStop(new ValidationFinding(Severity.Warning,
                    $"Sub invoice line hierarchy mismatch: GROUP line {group.Id} has total {Format(group.NetAmount)} but sum of child lines is {Format(childSum)}")
                {
                    Section = SectionCodes.Arithmetic,
                    Part = ValidationPart.FacturX
                });
            }
        }
    }

    private static VatGroup Group(List<VatGroup> groups, string? category, decimal percent)
    {
        VatGroup? group = groups.FirstOrDefault(candidate => candidate.Category == category && candidate.Percent == percent);

        if (group == null)
        {
            group = new VatGroup(category, percent);
            groups.Add(group);
        }

        return group;
    }

    /* ---------------------------------------------------------------- CII */

    private static Transaction? ReadCii(XmlElement root)
    {
        /* ZUGFeRD 2: SupplyChainTradeTransaction. ZUGFeRD 1: SpecifiedSupplyChainTradeTransaction. */
        XmlElement? trade = Child(root, "SupplyChainTradeTransaction") ?? Child(root, "SpecifiedSupplyChainTradeTransaction");

        if (trade == null)
        {
            return null;
        }

        var transaction = new Transaction();

        /*
         * The VAT breakdown of the document. A line with a VAT category but without a
         * rate gets the rate of the breakdown (Item.enrichProductFromVATBreakdown).
         */
        XmlElement? headerSettlement = Child(trade, "ApplicableHeaderTradeSettlement");
        List<XmlElement> breakdown = headerSettlement == null
            ? new List<XmlElement>()
            : Children(headerSettlement, "ApplicableTradeTax").ToList();

        foreach (XmlElement item in Children(trade, "IncludedSupplyChainTradeLineItem"))
        {
            transaction.Lines.Add(ReadCiiLine(item, breakdown));
        }

        /*
         * Mustang reads the allowances, the charges and the payable amount of the
         * document from the ZUGFeRD 2 element only. For ZUGFeRD 1 it takes the grand
         * total of SpecifiedTradeSettlementMonetarySummation.
         */
        XmlElement? zf1Settlement = Child(trade, "ApplicableSupplyChainTradeSettlement");
        XmlElement? zf1Summation = zf1Settlement == null ? null : Child(zf1Settlement, "SpecifiedTradeSettlementMonetarySummation");

        if (headerSettlement == null)
        {
            if (zf1Summation != null)
            {
                transaction.GrandTotalAmount = Amount(zf1Summation, "GrandTotalAmount");
                transaction.PrepaidAmount = Amount(zf1Summation, "TotalPrepaidAmount");
            }

            return transaction;
        }

        XmlElement settlement = headerSettlement;

        decimal transactionTotal = transaction.Lines.Where(line => line.IsCalculationRelevant).Sum(line => line.NetAmount);

        foreach (XmlElement element in Children(settlement, "SpecifiedTradeAllowanceCharge"))
        {
            XmlElement? tax = Child(element, "CategoryTradeTax");
            var allowanceCharge = new AllowanceCharge(
                Amount(element, "ActualAmount"),
                Amount(element, "CalculationPercent"),
                Amount(element, "BasisAmount"),
                tax == null ? null : Amount(tax, "RateApplicablePercent") ?? Amount(tax, "ApplicablePercent"),
                tax == null ? null : Text(tax, "CategoryCode"),
                transactionTotal);

            if (IsCharge(element))
            {
                transaction.Charges.Add(allowanceCharge);
            }
            else
            {
                transaction.Allowances.Add(allowanceCharge);
            }
        }

        foreach (XmlElement element in Children(settlement, "SpecifiedLogisticsServiceCharge"))
        {
            XmlElement? tax = Child(element, "AppliedTradeTax");
            transaction.Charges.Add(new AllowanceCharge(
                Amount(element, "AppliedAmount"),
                null,
                null,
                tax == null ? null : Amount(tax, "RateApplicablePercent") ?? Amount(tax, "ApplicablePercent"),
                tax == null ? null : Text(tax, "CategoryCode"),
                transactionTotal,
                isLogistics: true));
        }

        XmlElement? summation = Child(settlement, "SpecifiedTradeSettlementHeaderMonetarySummation");

        if (summation != null)
        {
            transaction.DuePayableAmount = Amount(summation, "DuePayableAmount");
            transaction.GrandTotalAmount = Amount(summation, "GrandTotalAmount");
            transaction.PrepaidAmount = Amount(summation, "TotalPrepaidAmount");
            transaction.RoundingAmount = Amount(summation, "RoundingAmount");
        }

        return transaction;
    }

    private static Line ReadCiiLine(XmlElement item, List<XmlElement> breakdown)
    {
        var line = new Line();

        XmlElement? document = Child(item, "AssociatedDocumentLineDocument");
        if (document != null)
        {
            line.Id = Text(document, "LineID");
            line.ParentId = Text(document, "ParentLineID");
            line.StatusCode = Text(document, "LineStatusReasonCode");
        }

        XmlElement? agreement = Child(item, "SpecifiedLineTradeAgreement") ?? Child(item, "SpecifiedSupplyChainTradeAgreement");
        XmlElement? netPrice = agreement == null ? null : Child(agreement, "NetPriceProductTradePrice");
        if (netPrice != null)
        {
            line.Price = Amount(netPrice, "ChargeAmount");
            line.BasisQuantity = Amount(netPrice, "BasisQuantity");
        }

        /* BilledQuantity for an invoice, RequestedQuantity for Order-X, DespatchedQuantity for a delivery. */
        XmlElement? delivery = Child(item, "SpecifiedLineTradeDelivery") ?? Child(item, "SpecifiedSupplyChainTradeDelivery");
        line.Quantity = delivery == null
            ? null
            : Amount(delivery, "BilledQuantity") ?? Amount(delivery, "RequestedQuantity") ?? Amount(delivery, "DespatchedQuantity");

        XmlElement? settlement = Child(item, "SpecifiedLineTradeSettlement") ?? Child(item, "SpecifiedSupplyChainTradeSettlement");
        if (settlement != null)
        {
            XmlElement? tax = Child(settlement, "ApplicableTradeTax");
            if (tax != null)
            {
                line.TaxPercent = Amount(tax, "RateApplicablePercent") ?? Amount(tax, "ApplicablePercent");
                line.TaxCategory = Text(tax, "CategoryCode");
            }

            if (line.TaxPercent == null && line.TaxCategory != null)
            {
                line.TaxPercent = breakdown
                    .Where(entry => Text(entry, "CategoryCode") == line.TaxCategory)
                    .Select(entry => Amount(entry, "RateApplicablePercent") ?? Amount(entry, "ApplicablePercent"))
                    .FirstOrDefault(percent => percent != null);
            }

            foreach (XmlElement element in Children(settlement, "SpecifiedTradeAllowanceCharge"))
            {
                var allowanceCharge = new AllowanceCharge(
                    Amount(element, "ActualAmount"),
                    Amount(element, "CalculationPercent"),
                    Amount(element, "BasisAmount"),
                    null,
                    null,
                    line.ItemBasis);

                if (IsCharge(element))
                {
                    line.Charges.Add(allowanceCharge);
                }
                else
                {
                    line.Allowances.Add(allowanceCharge);
                }
            }

            XmlElement? summation = Child(settlement, "SpecifiedTradeSettlementLineMonetarySummation")
                                    ?? Child(settlement, "SpecifiedTradeSettlementMonetarySummation");
            line.LineTotalAmount = summation == null ? null : Amount(summation, "LineTotalAmount");
        }

        line.Calculate();
        return line;
    }

    private static bool IsCharge(XmlElement allowanceCharge)
    {
        XmlElement? indicator = Child(allowanceCharge, "ChargeIndicator");
        string? value = indicator == null ? null : (Text(indicator, "Indicator") ?? indicator.InnerText);
        return string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
    }

    /* ---------------------------------------------------------------- UBL */

    private static Transaction ReadUbl(XmlElement root)
    {
        var transaction = new Transaction();

        foreach (XmlElement item in Children(root, "InvoiceLine").Concat(Children(root, "CreditNoteLine")))
        {
            var line = new Line
            {
                Id = Text(item, "ID"),
                Quantity = Amount(item, "InvoicedQuantity") ?? Amount(item, "CreditedQuantity"),
                LineTotalAmount = Amount(item, "LineExtensionAmount")
            };

            XmlElement? price = Child(item, "Price");
            if (price != null)
            {
                line.Price = Amount(price, "PriceAmount");
                line.BasisQuantity = Amount(price, "BaseQuantity");
            }

            XmlElement? taxCategory = Child(item, "Item") is XmlElement product ? Child(product, "ClassifiedTaxCategory") : null;
            if (taxCategory != null)
            {
                line.TaxPercent = Amount(taxCategory, "Percent");
                line.TaxCategory = Text(taxCategory, "ID");
            }

            foreach (XmlElement element in Children(item, "AllowanceCharge"))
            {
                var allowanceCharge = new AllowanceCharge(
                    Amount(element, "Amount"),
                    Amount(element, "MultiplierFactorNumeric"),
                    Amount(element, "BaseAmount"),
                    null,
                    null,
                    line.ItemBasis);

                if (string.Equals(Text(element, "ChargeIndicator"), "true", StringComparison.OrdinalIgnoreCase))
                {
                    line.Charges.Add(allowanceCharge);
                }
                else
                {
                    line.Allowances.Add(allowanceCharge);
                }
            }

            line.Calculate();
            transaction.Lines.Add(line);
        }

        decimal transactionTotal = transaction.Lines.Sum(line => line.NetAmount);

        foreach (XmlElement element in Children(root, "AllowanceCharge"))
        {
            XmlElement? tax = Child(element, "TaxCategory");
            var allowanceCharge = new AllowanceCharge(
                Amount(element, "Amount"),
                Amount(element, "MultiplierFactorNumeric"),
                Amount(element, "BaseAmount"),
                tax == null ? null : Amount(tax, "Percent"),
                tax == null ? null : Text(tax, "ID"),
                transactionTotal);

            if (string.Equals(Text(element, "ChargeIndicator"), "true", StringComparison.OrdinalIgnoreCase))
            {
                transaction.Charges.Add(allowanceCharge);
            }
            else
            {
                transaction.Allowances.Add(allowanceCharge);
            }
        }

        XmlElement? total = Child(root, "LegalMonetaryTotal");
        if (total != null)
        {
            transaction.DuePayableAmount = Amount(total, "PayableAmount");
            transaction.GrandTotalAmount = Amount(total, "TaxInclusiveAmount");
            transaction.PrepaidAmount = Amount(total, "PrepaidAmount");
            transaction.RoundingAmount = Amount(total, "PayableRoundingAmount");
        }

        return transaction;
    }

    /* ---------------------------------------------------------------- XML helpers */

    private static XmlElement? Child(XmlElement parent, string localName) =>
        parent.ChildNodes.OfType<XmlElement>().FirstOrDefault(element => element.LocalName == localName);

    private static IEnumerable<XmlElement> Children(XmlElement parent, string localName) =>
        parent.ChildNodes.OfType<XmlElement>().Where(element => element.LocalName == localName);

    private static string? Text(XmlElement parent, string localName)
    {
        string? value = Child(parent, localName)?.InnerText.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static decimal? Amount(XmlElement parent, string localName)
    {
        string? text = Text(parent, localName);

        return text != null && decimal.TryParse(text, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out decimal value)
            ? value
            : null;
    }

    internal static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Format(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);

    /* ---------------------------------------------------------------- model */

    private sealed class Transaction
    {
        public List<Line> Lines { get; } = new();
        public List<AllowanceCharge> Charges { get; } = new();
        public List<AllowanceCharge> Allowances { get; } = new();
        public decimal? DuePayableAmount { get; set; }
        public decimal? GrandTotalAmount { get; set; }
        public decimal? PrepaidAmount { get; set; }
        public decimal? RoundingAmount { get; set; }
    }

    private sealed class Line
    {
        public string? Id { get; set; }
        public string? ParentId { get; set; }
        public string? StatusCode { get; set; }
        public decimal? Price { get; set; }
        public decimal? BasisQuantity { get; set; }
        public decimal? Quantity { get; set; }
        public decimal? TaxPercent { get; set; }
        public string? TaxCategory { get; set; }
        public decimal? LineTotalAmount { get; set; }
        public List<AllowanceCharge> Allowances { get; } = new();
        public List<AllowanceCharge> Charges { get; } = new();
        public decimal NetAmount { get; private set; }

        /* A line without a status code, or with the status DETAIL, counts. */
        public bool IsCalculationRelevant => StatusCode == null || StatusCode == "DETAIL";

        private decimal EffectiveBasisQuantity => BasisQuantity is null or 0m ? 1m : BasisQuantity.Value;

        /* The basis of a percentage allowance of the line: quantity * price / basis quantity. */
        public decimal ItemBasis => (Quantity ?? 0m) * ((Price ?? 0m) / EffectiveBasisQuantity);

        /* LineCalculator in Mustang. */
        public void Calculate()
        {
            decimal allowanceTotal = Allowances.Sum(allowance => allowance.Amount) - Charges.Sum(charge => charge.Amount);

            decimal net = (Quantity ?? 0m) * (Price ?? 0m) / EffectiveBasisQuantity - Round2(allowanceTotal);
            NetAmount = Round2(net);

            /* A GROUP line without price gets the total of the XML. */
            if (NetAmount == 0m && StatusCode == "GROUP" && LineTotalAmount != null)
            {
                NetAmount = LineTotalAmount.Value;
            }
        }
    }

    private sealed class AllowanceCharge
    {
        public AllowanceCharge(decimal? actual, decimal? percent, decimal? basis, decimal? taxPercent, string? taxCategory,
            decimal defaultBasis, bool isLogistics = false)
        {
            TaxPercent = taxPercent;
            TaxCategory = taxCategory;

            if (actual != null)
            {
                Amount = actual.Value;
            }
            else if (percent != null)
            {
                Amount = (basis ?? defaultBasis) * percent.Value / 100m;
            }

            /* Mustang does not round the amount of a logistics service charge. */
            RoundedAmount = isLogistics ? Amount : Round2(Amount);
        }

        public decimal Amount { get; }
        public decimal RoundedAmount { get; }
        public decimal? TaxPercent { get; }
        public string? TaxCategory { get; }
    }

    private sealed class VatGroup
    {
        public VatGroup(string? category, decimal percent)
        {
            Category = category;
            Percent = percent;
        }

        public string? Category { get; }
        public decimal Percent { get; }
        public decimal Basis { get; private set; }
        public decimal Tax { get; private set; }

        public void Add(decimal basis, decimal tax)
        {
            Basis += basis;
            Tax += tax;
        }
    }
}
