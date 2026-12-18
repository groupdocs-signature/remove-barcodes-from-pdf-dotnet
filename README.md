# Removing Barcodes from PDF Documents in .NET

[![Product Page](https://img.shields.io/badge/Product%20Page-2865E0?style=for-the-badge&logo=appveyor&logoColor=white)](https://products.groupdocs.com/signature/net/)
[![Docs](https://img.shields.io/badge/Docs-2865E0?style=for-the-badge&logo=Hugo&logoColor=white)](https://docs.groupdocs.com/signature/net/)
[![Blog](https://img.shields.io/badge/Blog-2865E0?style=for-the-badge&logo=WordPress&logoColor=white)](https://blog.groupdocs.com/categories/groupdocs.signature-product-family/)
[![Free Support](https://img.shields.io/badge/Free%20Support-2865E0?style=for-the-badge&logo=Discourse&logoColor=white)](https://forum.groupdocs.com/c/signature/13)
[![Temporary License](https://img.shields.io/badge/Temporary%20License-2865E0?style=for-the-badge&logo=rocket&logoColor=white)](https://purchase.groupdocs.com/temp-license/100124)

## Overview

Barcode removal is a GroupDocs.Signature capability for .NET that deletes barcodes the library
added to a document - by symbology, by payload, by stored signature id, or all of them at once.
This repository shows the four selection strategies on four documents from a logistics and retail
workflow: a product sheet that ships to Europe only, a contract going out to the other party, a
cancelled shipping label, and a pick list whose bin moved.

The inputs come from the companion sample that adds those codes, so the two form a round trip.
Run with GroupDocs.Signature 26.12.1 on .NET 10. All numbers and ids are fictional.

## Technology Stack

- **Platform**: .NET 10, console project
- **Product**: GroupDocs.Signature 26.12.1
- **Formats**: the sample is tested on PDF
- **Symbologies in play**: Code 128, GS1-128, EAN-13, UPC-A, Code 39, ITF-14, Code 93

## Problem Statement

A barcode goes onto a document for a reason that expires. A product sheet carries both an EAN-13
and a UPC-A so one artwork serves two regions, and the European edition should not show the
American code. A contract carries per-page tracking codes that are useful inside your building and
noise outside it. A cancelled shipment's label must stop scanning. A pick list's bin code is wrong
once the bin moves.

In each case the document already exists, often already signed or sent, so re-generating it is
either impossible or produces a different file. What is needed is a surgical removal that appends
a small update to the file and leaves the rest of the content as it was.

## Solution Overview

`Signature.Delete` takes one signature, a list of signatures, a signature type or a list of types,
an id or a list of ids, and `Signature.Search` provides the objects to filter. Four strategies
cover the cases above:

- **By symbology** - compare `EncodeType.TypeName` against a `BarcodeTypes` member
- **By payload with `SkipExternal`** - only codes the library added, filtered by their text
- **By type** - `Delete(SignatureType.Barcode)`, the barcodes added with `Sign`, on all pages and
  symbologies, in one call
- **By stored id** - `Delete(signatureId)`, no search at all

And one rule governs all of them:

```csharp
File.Copy(sourcePath, outputPath, overwrite: true);
using var signature = new Signature(outputPath);
```

`Delete` writes into the document that is open and takes no output path. Open the original and the
original is what changes.

Removal is not redaction. In a PDF, `Delete` appends the change as an incremental update, so the
earlier revision - removed code included - is still inside the file and can be recovered from it.
Use removal to change what the page shows and what a search returns, not to erase data.

## Prerequisites

- **.NET** - 10.0 SDK
- **Package** - GroupDocs.Signature 26.12.1 from NuGet
- **Documents** - PDFs carrying barcodes added through the library, included under `documents/`
- **Licence** - optional; evaluation mode accepts documents of up to 2 pages

## Quick Start

```bash
dotnet run
```

To use a licence, set the `licensePath` constant in `ApplyLicense` (`Program.cs`) - it holds
`REPLACE_WITH_YOUR_LICENSE_PATH` - to the path of your `.lic` file. Without a licence the sample
runs in evaluation mode. Four documents are written to `Result/`, then read back and counted.

## Repository Structure

```
remove-barcodes-from-pdf-dotnet/
|
├── Program.cs                                      five methods and Main
├── RemoveBarcodesFromPdf.csproj                    net10.0, GroupDocs.Signature 26.12.1
├── LICENSE                                         MIT licence
├── .gitignore                                      keeps bin/, obj/, Result/ and *.lic out of git
├── .gitattributes                                  PDFs and images kept binary
└── documents/
    ├── product-sheet-with-ean-upc.pdf              EAN-13 and UPC-A
    ├── contract-with-page-tracking.pdf             Code 39 per page, Code 128 archive code
    ├── shipping-label-with-barcodes.pdf            Code 128 tracking and GS1-128 SSCC
    └── pick-list-with-warehouse-barcodes.pdf       ITF-14, Code 93 bin code, rotated Code 128
```

### File Descriptions

- `Program.cs` - `RemoveBarcodesOfType`, `RemovePageTrackingBarcodes`, `RemoveAllBarcodes`,
  `RemoveBarcodeById` and `ListBarcodes`, with a `Main` that runs all five and asserts the counts.
- `documents/` - the inputs. Outputs land in `Result/`, which is gitignored.

## Code Implementation

### Implementation: remove one symbology, keep the other

```csharp
var toRemove = new List<BaseSignature>();
foreach (BarcodeSignature code in
         signature.Search<BarcodeSignature>(new BarcodeSearchOptions { AllPages = true }))
{
    if (code.EncodeType.TypeName == type.TypeName)
    {
        toRemove.Add(code);
    }
}

DeleteResult result = signature.Delete(toRemove);
```

#### Technical Details

The method takes a `BarcodeType` and compares `EncodeType.TypeName` against it, so the call site
reads `RemoveBarcodesOfType(sheet, output, BarcodeTypes.UPCA)`. Comparing the type names rather
than the objects is deliberate: the search returns the symbology it detected, and `TypeName` is
the value both sides agree on.

The European edition of the sheet keeps its EAN-13 and loses the UPC-A. The run asserts exactly
that: one code removed, one left.

### Implementation: remove internal codes before a hand-off

```csharp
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
```

#### Technical Details

`SkipExternal = true` is the option worth remembering: the search then returns only codes that
GroupDocs.Signature added, ignoring barcodes printed into the page by whatever produced the PDF.
On a contract that may have come from a partner's template, that is the difference between
removing the tracking codes added by GroupDocs.Signature and trying to remove the printed ones.

The filter is two conditions: Code 39 and a payload that starts with the contract id plus `-P`.
The archive code on the last page is Code 128, so it fails the first condition and stays. Two
codes come off, one remains.

### Implementation: clear the added barcodes

```csharp
DeleteResult result = signature.Delete(SignatureType.Barcode);
```

#### Technical Details

No search: the barcodes added with `Sign`, on all pages and symbologies, in one call. For a
cancelled shipment it is exactly right - both the tracking code and the SSCC must stop scanning -
and it is the wrong call anywhere a code has to survive, because there is no filter to express
that. Check `Failed`, then search again to confirm nothing is left.

### Implementation: remove by the id you stored when signing

```csharp
File.Copy(sourcePath, outputPath, overwrite: true);
using var signature = new Signature(outputPath);

bool removed = signature.Delete(signatureId);
```

#### Technical Details

`Sign` returns every added code in `SignResult.Succeeded`, each with a `SignatureId`. An
application that writes those ids next to its own records can remove a specific code later with no
search at all - which is the most precise path, because it identifies the exact signature rather
than a pattern that might match two.

The sample stores the bin code's id as a constant to keep the demo self-contained; in a service
that id belongs in the row that tracks the document.

### Implementation: confirm the result

```csharp
List<BarcodeSignature> found =
    signature.Search<BarcodeSignature>(new BarcodeSearchOptions { AllPages = true });
Console.WriteLine($"{Path.GetFileName(path)}: {found.Count} barcode(s) left");
```

#### Technical Details

`Main` checks the return values and the counts left: one code left on the sheet, one on the
contract, none on the label, two on the pick list. `Delete(id)` returns false when no signature
has that id; the list and type forms return a `DeleteResult` with 0 in `Succeeded`. None of them
throws, so check the value - the sample also counts what is left.

## Which selection strategy should you reach for?

The stored id, whenever you have it - it names one signature and needs no search. Symbology or
payload filtering when you do not, and `SkipExternal` with them so you only touch codes added by
GroupDocs.Signature. `Delete(SignatureType.Barcode)` only when nothing should remain, because it
cannot keep anything; a code it could not remove is listed in `Failed`.

## Best Practices

Copy before opening, every time. The API has no output path and no undo.

Store the `SignatureId` values that `Sign` hands back. They turn a later removal from a search and
a guess into one call.

Set `SkipExternal` when filtering by payload or symbology on documents you did not generate.
Without it, the search also returns printed barcodes that no delete call can remove, and your
filter counts become hard to explain.

Compare symbologies through `EncodeType.TypeName`, not by casting or by text equality on a label
you wrote yourself.

Check `Failed` as well as `Succeeded`, and verify by listing afterwards. I treat the final listing
as part of the operation rather than a test, because for an outgoing document "how many codes are
on it now" is the only question that matters.

## Additional Resources

* **Adding These Barcodes** - the companion sample that puts the codes on these documents:
  [Read the article](https://docs.groupdocs.com/signature/net/use-cases/barcodes-on-pdf-shipping-retail-warehouse/)

* **Removing Barcodes from PDF Documents in .NET: Integration Guide** - the guide for this build:
  [Read the article](https://docs.groupdocs.com/signature/net/use-cases/remove-barcodes-from-pdf/)

* **How Logistics Teams Take Barcodes Back Off a PDF in .NET** - the same build in article form:
  [Read the article](https://blog.groupdocs.com/signature/remove-barcodes-from-pdf-net/)

* **Delete Barcode Signatures from Documents** - the delete API reference:
  [Read the article](https://docs.groupdocs.com/signature/net/delete-barcode-signatures-from-documents/)

* **Advanced Search for Barcode Signatures** - the search options, including `SkipExternal`:
  [Read the article](https://docs.groupdocs.com/signature/net/advanced-search-for-barcode-signatures/)

## Keywords

`remove barcode pdf`, `delete barcode c#`, `groupdocs signature`, `skipexternal`, `signatureid`,
`delete by signature id`, `signaturetype.barcode`, `deleteresult`, `upc-a`, `ean-13`, `code 39`,
`code 128`, `gs1-128`, `page tracking barcode`, `cancelled shipping label`, `pick list`,
`encodetype.typename`, `barcode search`, `dotnet pdf`, `signature removal`

## Support

For technical support, visit:
- [Free Support Forum](https://forum.groupdocs.com/c/signature/13)
- [Product Documentation](https://docs.groupdocs.com/signature/net/)
- [API Reference](https://reference.groupdocs.com/signature/net/)
- [Get Temporary License](https://purchase.groupdocs.com/temp-license/100124)
