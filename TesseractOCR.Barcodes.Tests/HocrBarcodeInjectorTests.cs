//
// HocrBarcodeInjectorTests.cs
//
// Author: Kees van Spelde <sicos2002@hotmail.com>
//
// Copyright 2021-2027 Kees van Spelde
//
// Licensed under the Apache License, Version 2.0 (the "License");
//
// - You may not use this file except in compliance with the License.
// - You may obtain a copy of the License at
//
//   http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.HOCR;
using BarcodeFormat = ZXingCpp.BarcodeFormat;

namespace TesseractOCR.Barcodes.Tests;

[TestClass]
public sealed class HocrBarcodeInjectorTests
{
    #region Inject
    [TestMethod]
    public void InjectPreservesXhtmlNamespaceAndAddsBarcodeHierarchyAndBounds()
    {
        const string input = "<?xml version=\"1.0\"?><!DOCTYPE html><html xmlns=\"http://www.w3.org/1999/xhtml\"><body><div class=\"ocr_page\" title=\"bbox 0 0 200 100\"><span class=\"ocrx_word\" title=\"bbox 4 5 30 20; x_wconf 95\">Text</span></div></body></html>";
        var barcode = new BarcodeResult("QR<&>42", BarcodeFormat.QRCode, new HocrRect(21, 31, 47, 19));

        var result = new HocrBarcodeInjector().Inject(input, new[] { barcode });
        var document = XDocument.Parse(result);
        var ns = XNamespace.Get("http://www.w3.org/1999/xhtml");
        var block = document.Descendants(ns + "div").Single(element => (string?)element.Attribute("id") == "block_bc_0");
        var word = block.Descendants(ns + "span").Single(element => (string?)element.Attribute("class") == "ocrx_word");

        Assert.AreEqual("bbox 21 31 68 50", (string?)block.Attribute("title"));
        Assert.AreEqual("bbox 21 31 68 50; x_wconf 100", (string?)word.Attribute("title"));
        Assert.AreEqual("QR<&>42", word.Value);
        Assert.AreEqual("QR Code", (string?)word.Attribute("data-barcode-format"));
        Assert.AreEqual("ocr_page", (string?)block.Parent?.Attribute("class"));
    }
    #endregion

    #region GetHocrDocument
    /// <summary>Preserves injected barcode data in the parsed result.</summary>
    [TestMethod]
    public void GetHocrDocumentParsesInjectedBarcode()
    {
        var barcodes = new[] { new BarcodeResult("QR<&>42", BarcodeFormat.QRCode, new HocrRect(21, 31, 47, 19)) };
        var hocr = new HocrBarcodeInjector().Inject("<html><body><div class='ocr_page'></div></body></html>", barcodes);
        var result = new BarcodeProcessingResult(hocr, barcodes);
        var word = result.GetHocrDocument().Words.Single();

        Assert.AreEqual("QR<&>42", word.Text);
        Assert.AreEqual("QR Code", word.Attributes["data-barcode-format"]);
        Assert.AreEqual(21, word.BoundingBox!.Value.X1);
        Assert.AreEqual(68, word.BoundingBox.Value.X2);
        Assert.AreEqual(hocr, result.Hocr);
        Assert.ThrowsExactly<System.FormatException>(() => new BarcodeProcessingResult("invalid", barcodes).GetHocrDocument());
    }
    #endregion
}
