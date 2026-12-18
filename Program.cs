// Topic: Remove barcodes from PDF documents - drop the UPC-A code from a product sheet, take the internal page-tracking
// codes off a contract before it is sent, clear every code from a cancelled shipping label, and remove one bin code from
// a pick list by the signature id that was saved when it was added. Uses GroupDocs.Signature for .NET.
// All names, numbers and addresses in this sample are fictional.

using GroupDocs.Signature;
using GroupDocs.Signature.Domain;
using GroupDocs.Signature.Options;

namespace Demo.RemoveBarcodesFromPdf;

internal static class Program
{
    private const string DocsFolder = "documents";
    private const string ResultFolder = "Result";

    private const string ContractId = "CTR-2026-0042";

    // The id that Sign returned when the bin code A-12-03 was added to the pick list. A warehouse system keeps it
    // next to the pick list record, so the code can be removed later without searching for it.
    private const string BinCodeSignatureId = "5d3b288c-72d6-4c8d-a7fb-613db1eff2c3";

    private static int Main()
    {
        Directory.CreateDirectory(ResultFolder);
        ApplyLicense();

        string productSheet = Path.Combine(DocsFolder, "product-sheet-with-ean-upc.pdf");
        string contract = Path.Combine(DocsFolder, "contract-with-page-tracking.pdf");
        string shippingLabel = Path.Combine(DocsFolder, "shipping-label-with-barcodes.pdf");
        string pickList = Path.Combine(DocsFolder, "pick-list-with-warehouse-barcodes.pdf");

        foreach (string file in new[] { productSheet, contract, shippingLabel, pickList })
        {
            if (!File.Exists(file))
            {
                Console.Error.WriteLine($"Missing input: {Path.GetFullPath(file)}");
                return 1;
            }
        }

        string euProductSheet = Path.Combine(ResultFolder, "product-sheet-without-upc.pdf");
        string outgoingContract = Path.Combine(ResultFolder, "contract-without-page-tracking.pdf");
        string cancelledLabel = Path.Combine(ResultFolder, "shipping-label-barcodes-removed.pdf");
        string updatedPickList = Path.Combine(ResultFolder, "pick-list-without-bin-code.pdf");

        int upcRemoved = RemoveBarcodesOfType(productSheet, euProductSheet, BarcodeTypes.UPCA);
        int trackingRemoved = RemovePageTrackingBarcodes(contract, outgoingContract, ContractId);
        int labelCodesRemoved = RemoveAllBarcodes(shippingLabel, cancelledLabel);
        bool binCodeRemoved = RemoveBarcodeById(pickList, updatedPickList, BinCodeSignatureId);

        Console.WriteLine();
        int leftOnSheet = ListBarcodes(euProductSheet);
        int leftOnContract = ListBarcodes(outgoingContract);
        int leftOnLabel = ListBarcodes(cancelledLabel);
        int leftOnPickList = ListBarcodes(updatedPickList);

        bool ok = upcRemoved == 1 && leftOnSheet == 1
                  && trackingRemoved == 2 && leftOnContract == 1
                  && labelCodesRemoved == 2 && leftOnLabel == 0
                  && binCodeRemoved && leftOnPickList == 2;
        Console.WriteLine();
        Console.WriteLine(ok ? "All barcodes were removed as expected." : "Unexpected result - check the lines above.");
        return ok ? 0 : 2;
    }

    private static void ApplyLicense()
    {
        // Point this at your .lic file to remove evaluation limits.
        // Get a free temporary licence: https://purchase.groupdocs.com/temporary-license
        const string licensePath = "REPLACE_WITH_YOUR_LICENSE_PATH";
        if (File.Exists(licensePath))
        {
            new License().SetLicense(licensePath);
            Console.WriteLine("[license] applied");
        }
        else
        {
            Console.WriteLine("[license] no licence set - running in evaluation mode");
        }
    }

    /// <summary>
    /// Removes the barcodes of one symbology and keeps the others - here the UPC-A code of a product sheet that is
    /// only sold in Europe, where the EAN-13 code stays.
    /// </summary>
    /// <remarks>
    /// <c>Delete</c> saves the change into the document that was opened, so the sheet is copied to the output path
    /// first. <c>Search</c> with <see cref="BarcodeSearchOptions"/> returns every barcode, and the code is picked by
    /// comparing <c>EncodeType.TypeName</c> with the wanted <see cref="BarcodeTypes"/> value. The list goes to one
    /// <c>Delete</c> call; <see cref="DeleteResult"/> reports the removed and the failed codes.
    /// </remarks>
    private static int RemoveBarcodesOfType(string sourcePath, string outputPath, BarcodeType type)
    {
        File.Copy(sourcePath, outputPath, overwrite: true);
        using var signature = new Signature(outputPath);

        var toRemove = new List<BaseSignature>();
        foreach (BarcodeSignature code in signature.Search<BarcodeSignature>(new BarcodeSearchOptions { AllPages = true }))
        {
            if (code.EncodeType.TypeName == type.TypeName)
            {
                toRemove.Add(code);
            }
        }

        DeleteResult result = signature.Delete(toRemove);
        Console.WriteLine($"Product sheet: {result.Succeeded.Count} {type.TypeName} code(s) removed, {result.Failed.Count} failed -> {outputPath}");
        return result.Succeeded.Count;
    }

    /// <summary>
    /// Removes the internal page-tracking barcodes from every page of a contract before it goes to the other party,
    /// and keeps the archive barcode on the last page.
    /// </summary>
    /// <remarks>
    /// <c>SkipExternal = true</c> makes the search return only codes that GroupDocs.Signature added, not barcodes
    /// printed as part of the page. The tracking codes are Code 39 and carry the contract number followed by
    /// "-P" and the page number; the archive code is Code 128, so it does not match and stays.
    /// </remarks>
    private static int RemovePageTrackingBarcodes(string sourcePath, string outputPath, string contractId)
    {
        File.Copy(sourcePath, outputPath, overwrite: true);
        using var signature = new Signature(outputPath);

        var options = new BarcodeSearchOptions { AllPages = true, SkipExternal = true };
        var toRemove = new List<BaseSignature>();
        foreach (BarcodeSignature code in signature.Search<BarcodeSignature>(options))
        {
            bool isPageCode = code.EncodeType.TypeName == BarcodeTypes.Code39.TypeName
                              && code.Text != null && code.Text.StartsWith($"{contractId}-P");
            if (isPageCode)
            {
                toRemove.Add(code);
            }
        }

        DeleteResult result = signature.Delete(toRemove);
        foreach (BaseSignature removed in result.Succeeded)
        {
            Console.WriteLine($"  removed page-tracking code on page {removed.PageNumber}");
        }
        Console.WriteLine($"Contract: {result.Succeeded.Count} code(s) removed, {result.Failed.Count} failed -> {outputPath}");
        return result.Succeeded.Count;
    }

    /// <summary>
    /// Removes the barcodes that GroupDocs.Signature added to a document - here the tracking and SSCC codes of a
    /// shipping label whose shipment was cancelled.
    /// </summary>
    /// <remarks>
    /// <c>Delete(SignatureType.Barcode)</c> needs no search first and works on all pages and symbologies in one call.
    /// Only barcodes that were added with the <c>Sign</c> method are removed; a code it cannot remove is listed in
    /// <c>Failed</c>.
    /// </remarks>
    private static int RemoveAllBarcodes(string sourcePath, string outputPath)
    {
        File.Copy(sourcePath, outputPath, overwrite: true);
        using var signature = new Signature(outputPath);

        DeleteResult result = signature.Delete(SignatureType.Barcode);
        Console.WriteLine($"Shipping label: {result.Succeeded.Count} code(s) removed, {result.Failed.Count} failed -> {outputPath}");
        return result.Succeeded.Count;
    }

    /// <summary>
    /// Removes one barcode by the signature id that was saved when the code was added - here the bin code of a pick
    /// list after the bin was moved.
    /// </summary>
    /// <remarks>
    /// <c>Sign</c> returns each added code in <c>SignResult.Succeeded</c> with its <c>SignatureId</c>. An application
    /// that stores that id can remove the code later with <c>Delete(signatureId)</c>, without a search. The call
    /// returns true when a signature with that id was found and removed.
    /// </remarks>
    private static bool RemoveBarcodeById(string sourcePath, string outputPath, string signatureId)
    {
        File.Copy(sourcePath, outputPath, overwrite: true);
        using var signature = new Signature(outputPath);

        bool removed = signature.Delete(signatureId);
        Console.WriteLine($"Pick list: barcode {signatureId} removed: {removed} -> {outputPath}");
        return removed;
    }

    /// <summary>
    /// Prints the barcodes that are still in a document and returns how many there are.
    /// </summary>
    /// <remarks>
    /// Run it on the changed file to confirm a removal: a search with <c>AllPages</c> lists each remaining code with
    /// its page, symbology and text.
    /// </remarks>
    private static int ListBarcodes(string path)
    {
        using var signature = new Signature(path);
        List<BarcodeSignature> found = signature.Search<BarcodeSignature>(new BarcodeSearchOptions { AllPages = true });
        Console.WriteLine($"{Path.GetFileName(path)}: {found.Count} barcode(s) left");
        foreach (BarcodeSignature code in found)
        {
            Console.WriteLine($"  page {code.PageNumber}, {code.EncodeType.TypeName}: {code.Text}");
        }
        return found.Count;
    }
}
