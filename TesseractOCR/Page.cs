//
// Page.cs
//
// Author: Kees van Spelde <sicos2002@hotmail.com>
//
// Copyright 2012-2019 Charles Weld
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using TesseractOCR.Exceptions;
using TesseractOCR.Enums;
using TesseractOCR.Helpers;
using TesseractOCR.Internal;
using TesseractOCR.Interop;
using TesseractOCR.Layout;

// ReSharper disable UnusedMember.Global

namespace TesseractOCR;

/// <summary>
///     A Tesseract page
/// </summary>
public sealed class Page : DisposableBase
{
    #region Consts
    /// <summary>
    ///     XHTML begin Tag
    /// </summary>
    public const string XhtmlBeginTag =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
        + "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Transitional//EN\"\n"
        + "    \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-transitional.dtd\">\n"
        + "<html xmlns=\"http://www.w3.org/1999/xhtml\" xml:lang=\"en\" "
        + "lang=\"en\">\n <head>\n  <title></title>\n"
        + "<meta http-equiv=\"Content-Type\" content=\"text/html;"
        + "charset=utf-8\" />\n"
        + "  <meta name='ocr-system' content='tesseract' />\n"
        + "  <meta name='ocr-capabilities' content='ocr_page ocr_carea ocr_par"
        + " ocr_line ocrx_word"
        + "'/>\n"
        + "</head>\n<body>\n";

    /// <summary>
    ///     XHTML end Tag
    /// </summary>
    public const string XhtmlEndTag = " </body>\n</html>\n";

    /// <summary>
    ///     HTML begin tag
    /// </summary>
    public const string HtmlBeginTag =
        "<!DOCTYPE html PUBLIC \"-//W3C//DTD HTML 4.01 Transitional//EN\""
        + " \"http://www.w3.org/TR/html4/loose.dtd\">\n"
        + "<html>\n<head>\n<title></title>\n"
        + "<meta http-equiv=\"Content-Type\" content=\"text/html;"
        + "charset=utf-8\" />\n<meta name='ocr-system' content='tesseract'/>\n"
        + "</head>\n<body>\n";

    /// <summary>
    ///     HTML end tag
    /// </summary>
    public const string HtmlEndTag = "</body>\n</html>\n";
    #endregion

    #region Fields
    private bool _runRecognitionPhase;
    private Rect _regionOfInterest;
    #endregion

    #region Properties
    /// <summary>
    ///     Returns a reference to the <see cref="TesseractOCR.Engine"/>
    /// </summary>
    public Engine Engine { get; }

    /// <summary>
    ///     Returns the <see cref="Pix"/> <see cref="Image" /> that is being ocr'd
    /// </summary>
    public Pix.Image Image { get; }

    /// <summary>
    ///     Returns the name of the <see cref="Image"/> being ocr'd
    /// </summary>
    /// <remarks>
    ///     This is also used for some of the more advanced functionality such as identifying the associated UZN file if
    ///     present
    /// </remarks>
    public string ImageName { get; }

    /// <summary>
    ///     Returns the current region of interest being parsed
    /// </summary>
    public Rect RegionOfInterest
    {
        get => _regionOfInterest;
        set
        {
            if (value.X1 < 0 || value.Y1 < 0 || value.X2 > Image.Width || value.Y2 > Image.Height)
                throw new ArgumentException("The region of interest to be processed must be within the image bounds", nameof(value));

            if (_regionOfInterest == value) return;

            _regionOfInterest = value;

            // Update region of interest in image
            TessApi.Native.BaseApiSetRectangle(Engine.PoolSafeHandle, _regionOfInterest.X1, _regionOfInterest.Y1, _regionOfInterest.Width, _regionOfInterest.Height);

            // Request rerun of recognition on the next call that requires recognition
            _runRecognitionPhase = false;
        }
    }

    /// <summary>
    ///     Return text orientation of each block as determined in an earlier page layout analysis operation.
    ///     Orientation is returned as the number of ccw 90-degree rotations (in [0..3]) required to make the
    ///     text in the block upright (readable). Note that this may not necessary be the block orientation preferred
    ///     for recognition (such as the case of vertical CJK text). Also returns whether the text in the block is
    ///     believed to have vertical writing direction (when in an upright page orientation).
    ///     The returned array is of length equal to the number of text blocks, which may be less than the total number of blocks.
    ///     The ordering is intended to be consistent with GetTextLines().
    /// </summary>
    /// <remarks>
    ///     Item1 = Orientation as the number of ccw 90-degree rotations (in [0..3]) required to make the
    ///     text in the block upright (readable),br/>
    ///     Item2 = Returns whether the text in the block is believed to have vertical writing direction
    ///     (when in an upright page orientation)
    /// </remarks>
    public Tuple<int[], bool[]> BlockTextOrientations
    {
        get
        {
            TessApi.Native.BaseGetBlockTextOrientations(Engine.Handle, out var orientation, out var writing);
            return new Tuple<int[], bool[]>(orientation, writing);
        }
    }

    /// <summary>
    ///     Returns the segmentation mode used to OCR the specified <see cref="Image"/>
    /// </summary>
    public PageSegMode SegmentMode { get; }

    /// <summary>
    ///     Returns the page number
    /// </summary>
    public int Number { get; internal set; }

    /// <summary>
    ///     Returns the thresholded <see cref="Image"/> that was OCR'd
    /// </summary>
    /// <returns>The <see cref="Image"/> in grayscale</returns>
    public Pix.Image ThresholdedImage
    {
        get
        {
            Recognize();

            var pixHandle = TessApi.Native.BaseApiGetThresholdedImage(Engine.Handle);
            return pixHandle == IntPtr.Zero 
                ? throw new TesseractException("Failed to get thresholded image") 
                : Pix.Image.Create(pixHandle);
        }
    }

    /// <summary>
    ///     Returns the scale factor for thresholded <see cref="Image"/> that was OCR'd
    /// </summary>
    /// <returns>The scale factor</returns>
    public int ThresholdedImageScaleFactor => TessApi.Native.BaseAPIGetThresholdedImageScaleFactor(Engine.Handle);

    /// <summary>
    ///     Returns a <see cref="Blocks" /> object that is used to iterate over the page's layout as defined by the
    ///     current <see cref="RegionOfInterest" />.
    /// </summary>
    /// <remarks>
    ///     A page is build like this --> <see cref="Blocks"/> (with one or more <see cref="Block"/> objects) --> <br/>
    ///     <see cref="Paragraphs"/> (with one or more <see cref="Paragraph"/> objects) --> <see cref="TextLines"/> <br/>
    ///     with (one or more in a <see cref="TextLine"/> objects) --> <see cref="Words"/> (with one ore more <br/>
    ///     <see cref="Word"/> objects) --> <see cref="Symbols"/> (with one ore more <see cref="Symbol"/> objects)
    /// </remarks>
    /// <returns>A enumerator at the <see cref="Blocks"/> level</returns>
    public Blocks Layout
    {
        get
        {
            Guard.Verify(SegmentMode != PageSegMode.OsdOnly, "Cannot analyse image layout when using OSD only page segmentation, please use DetectBestOrientation instead");

            Recognize();
            return new Blocks(Engine.Handle, Image.Handle);
        }
    }

    /// <summary>
    ///     Returns the page's content as plain text
    /// </summary>
    /// <returns>The OCR'd output as text string</returns>
    public string Text
    {
        get
        {
            Recognize();
            return TessApi.BaseApiGetUTF8Text(Engine.PoolSafeHandle);
        }
    }

    /// <summary>
    ///     Returns the page's content as HOCR text
    /// </summary>
    /// <param name="useXHtml">True to use XHTML Output, False to HTML Output</param>
    /// <param name="hocrCharBoxes">True to include character boxes in the HOCR output, False otherwise</param>
    /// <returns>The OCR'd output as an HOCR text string</returns>
    public string HOcrText(bool useXHtml = false, bool hocrCharBoxes = false)
    {
        Recognize();

        Engine.SetVariable("hocr_char_boxes", hocrCharBoxes);
        var result = TessApi.BaseApiGetHOcrText(Engine.PoolSafeHandle, Number);

        return useXHtml
            ? XhtmlBeginTag + result + XhtmlEndTag
            : HtmlBeginTag + result + HtmlEndTag;
    }

    /// <summary>
    ///     Returns a copy of the page image with recognized elements outlined by confidence.
    /// </summary>
    /// <remarks>
    ///     The selected level uses Tesseract's recognition results, including symbols even when hOCR character boxes
    ///     are disabled. Boxes are red below 50%, orange from 50% to below 80%, and green from 80% to 100%.
    ///     The image uses original page coordinates, including when a region of interest is set. The source image
    ///     is not modified. Dispose the returned image. Confidence is displayed as a rounded whole percentage;
    ///     use <see cref="Layout"/> to inspect exact text and confidence. Labels can overlap on dense pages.
    /// </remarks>
    /// <param name="level">The recognition level to outline; defaults to words.</param>
    /// <returns>A new 32-bit image with one-pixel outlines and confidence labels.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The level is not a valid iterator level.</exception>
    public Pix.Image GetHOcrImage(PageIteratorLevel level = PageIteratorLevel.Word)
    {
        return GetHOcrImage(level, true);
    }

    /// <summary>
    ///     Returns a copy of the page image with words outlined by confidence.
    /// </summary>
    /// <param name="showConfidence">Whether to draw the confidence as a rounded whole percentage.</param>
    /// <returns>A new 32-bit image. The caller must dispose it.</returns>
    public Pix.Image GetHOcrImage(bool showConfidence)
    {
        return GetHOcrImage(PageIteratorLevel.Word, showConfidence);
    }

    /// <summary>
    ///     Returns a copy of the page image with recognized elements outlined by confidence.
    /// </summary>
    /// <param name="level">The recognition level to outline.</param>
    /// <param name="showConfidence">Whether to draw the confidence as a rounded whole percentage.</param>
    /// <returns>A new 32-bit image. The caller must dispose it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The level is not a valid iterator level.</exception>
    public Pix.Image GetHOcrImage(PageIteratorLevel level, bool showConfidence)
    {
        return GetHOcrImage(level, showConfidence, 12);
    }

    /// <summary>Returns a copy of the page with confidence-colored outlines and optional scaled labels.</summary>
    /// <param name="level">The recognition level to outline.</param>
    /// <param name="showConfidence">Whether to draw confidence labels.</param>
    /// <param name="labelHeight">Label height in pixels, from 8 through 128.</param>
    /// <returns>A new 32-bit image. The caller must dispose it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The level or label height is invalid.</exception>
    public unsafe Pix.Image GetHOcrImage(PageIteratorLevel level, bool showConfidence, int labelHeight)
    {
        VerifyNotDisposed();

        if (level is < PageIteratorLevel.Block or > PageIteratorLevel.Symbol)
            throw new ArgumentOutOfRangeException(nameof(level));

        if (labelHeight is < 8 or > 128)
            throw new ArgumentOutOfRangeException(nameof(labelHeight));

        if (Image.IsDisposed)
            throw new ObjectDisposedException(nameof(Image));

        Recognize();
        
        var imageHandle = Image.Depth == 32
            ? LeptonicaApi.Native.pixCopy(IntPtr.Zero, Image.Handle)
            : LeptonicaApi.Native.pixConvertTo32(Image.Handle);
        
        if (imageHandle == IntPtr.Zero)
            throw new LeptonicaException("Failed to create image for OCR visualization");

        var result = Pix.Image.Create(imageHandle);
        try
        {
            var iterator = new HandleRef(this, TessApi.Native.BaseApiGetIterator(Engine.Handle));
            if (iterator.Handle == IntPtr.Zero)
                throw new TesseractException("Failed to get recognition iterator");

            try
            {
                TessApi.Native.PageIteratorBegin(iterator);
                var data = result.GetData();
                var boxes = new List<(int left, int top, int right, int bottom, float confidence, uint color)>();
                do
                {
                    if (TessApi.Native.PageIteratorBoundingBox(iterator, level, out var left, out var top, out var right, out var bottom) != Constants.True)
                        continue;

                    left = System.Math.Max(0, left);
                    top = System.Math.Max(0, top);
                    right = System.Math.Min(result.Width, right);
                    bottom = System.Math.Min(result.Height, bottom);
                    if (left >= right || top >= bottom)
                        continue;

                    var confidence = TessApi.Native.ResultIteratorGetConfidence(iterator, level);
                    var color = confidence < 50 ? 0xbb2828ffu : confidence < 80 ? 0xc36a00ffu : 0x23804fffu;
                    boxes.Add((left, top, right, bottom, confidence, color));

                } while (TessApi.Native.ResultIteratorNext(iterator, level) != Constants.False);

                if (showConfidence)
                    foreach (var box in boxes)
                        ConfidenceLabel.Draw(result, data, box.left, box.top, box.bottom, box.confidence, box.color, labelHeight);

                var pixels = (uint*)data.PixData;

                foreach (var box in boxes)
                {
                    for (var x = box.left; x < box.right; x++)
                    {
                        if (pixels == null) continue;
                        pixels[box.top * data.WordsPerLine + x] = box.color;
                        pixels[(box.bottom - 1) * data.WordsPerLine + x] = box.color;
                    }

                    for (var y = box.top + 1; y < box.bottom - 1; y++)
                    {
                        if (pixels == null) continue;
                        pixels[y * data.WordsPerLine + box.left] = box.color;
                        pixels[y * data.WordsPerLine + box.right - 1] = box.color;
                    }
                }
            }
            finally
            {
                TessApi.Native.PageIteratorDelete(iterator);
            }
        }
        catch
        {
            result.Dispose();
            throw;
        }

        return result;
    }

    /// <summary>
    ///     Return the page's content as an Alto text
    /// </summary>
    /// <returns>The OCR'd output as an Alto text string.</returns>
    public string AltoText
    {
        get
        {
            Recognize();
            return TessApi.BaseApiGetAltoText(Engine.Handle, Number);
        }
    }

    /// <summary>
    ///     Return the page's content as TSV text.
    /// </summary>
    /// <returns>The OCR'd output as a Tsv text string</returns>
    public string TsvText
    {
        get
        {
            Recognize();
            return TessApi.BaseApiGetTsvText(Engine.Handle, Number);
        }
    }

    /// <summary>
    ///     Returns the page's content as box text
    /// </summary>
    /// <returns>The OCR'd output as a box text string</returns>
    public string BoxText
    {
        get
        {
            Recognize();
            return TessApi.BaseApiGetBoxText(Engine.Handle, Number);
        }
    }

    /// <summary>
    ///     Returns the page's content as LSTM box text
    /// </summary>
    /// <returns>The OCR'd output as a LSTMBox text string</returns>
    public string LstmBoxText
    {
        get
        {
            Recognize();
            return TessApi.BaseApiGetLSTMBoxText(Engine.Handle, Number);
        }
    }

    /// <summary>
    ///     Returns the page's content as a word string box text
    /// </summary>
    /// <returns>The OCR'd output as a WordStrBox text string</returns>
    public string WordStrBoxText
    {
        get
        {
            Recognize();
            return TessApi.BaseApiGetWordStrBoxText(Engine.Handle, Number);
        }
    }

    /// <summary>
    ///     Returns the page's content as UNLV text
    /// </summary>
    /// <returns>The OCR'd output as an UNLV text string</returns>
    public string UnlvText
    {
        get
        {
            Recognize();
            return TessApi.BaseApiGetUnlvText(Engine.Handle);
        }
    }

    /// <summary>
    ///     Returns the mean confidence of the recognized text on a scale from 0 to 1.
    /// </summary>
    public float MeanConfidence
    {
        get
        {
            Recognize();
            return TessApi.Native.BaseApiMeanTextConf(Engine.PoolSafeHandle) / 100.0f;
        }
    }

    /// <summary>
    ///     Returns the mean confidence as a percentage with two decimal places using the current culture.
    /// </summary>
    public string MeanConfidencePercentage => (MeanConfidence * 100f).ToString("F2", System.Globalization.CultureInfo.CurrentCulture) + "%";
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates the <see cref="Page"/> object
    /// </summary>
    /// <param name="engine"><see cref="TesseractOCR.Engine"/></param>
    /// <param name="image">The <see cref="Pix"/> <see cref="Image" /> that is being ocr'd</param>
    /// <param name="imageName">The name of the <see cref="Image" /> being ocr'd</param>
    /// <param name="regionOfInterest">The current region of interest being parsed</param>
    /// <param name="segmentMode">The <see cref="PageSegMode"/> used to OCR the specified <see cref="Image" /></param>
    /// <param name="number">The page number</param>
    internal Page(
        Engine engine,
        Pix.Image image,
        string imageName,
        Rect regionOfInterest,
        PageSegMode segmentMode,
        int number)
    {
        Engine = engine;
        Image = image;
        ImageName = imageName;
        RegionOfInterest = regionOfInterest;
        SegmentMode = segmentMode;
        Number = number;
    }
    #endregion

    #region DetectOrientation
    /// <summary>
    ///     Detects the page orientation, with corresponding confidence when using <see cref="PageSegMode.OsdOnly" />
    /// </summary>
    /// <remarks>
    ///     If using full page segmentation mode (i.e. AutoOsd) then consider using <see cref="Layout" /> instead as
    ///     this also provides a deskew angle which isn't available when just performing orientation detection.
    /// </remarks>
    /// <param name="orientation">The detected clockwise page rotation in degrees (0, 90, 180, or 270)</param>
    /// <param name="confidence">The confidence level of the orientation (15 is reasonably confident)</param>
    public void DetectOrientation(out int orientation, out float confidence)
    {
        DetectOrientationAndScript(out orientation, out confidence, out _, out _);
    }
    #endregion

    #region DetectOrientationAndScript
    /// <summary>
    ///     Detects the page orientation, with corresponding confidence when using <see cref="PageSegMode.OsdOnly" />.
    /// </summary>
    /// <remarks>
    ///     If using full page segmentation mode (i.e. <see cref="PageSegMode.AutoOsd"/>) then consider using <see cref="Layout" />
    ///     instead as this because this also provides a deskew angle which isn't available when just performing orientation detection.
    /// </remarks>
    /// <param name="orientation">The detected clockwise page rotation in degrees (0, 90, 180, or 270)</param>
    /// <param name="confidence">The confidence level of the orientation (15 is reasonably confident)</param>
    /// <param name="scriptName"><see cref="ScriptName"/></param>
    /// <param name="scriptConfidence">The confidence level in the script</param>
    public void DetectOrientationAndScript(out int orientation, out float confidence, out ScriptName scriptName, out float scriptConfidence)
    {
        Logger.LogInformation("Detection orientation and script name");

        if (TessApi.Native.BaseAPIDetectOrientationScript(Engine.Handle, out var orientDeg, out var orientConf, out var scriptNameHandle, out var scriptConf) != 0)
        {
            orientation = orientDeg;
            confidence = orientConf;

            if (scriptNameHandle != IntPtr.Zero)
            {
                var value = MarshalHelper.PtrToString(scriptNameHandle, Encoding.ASCII);
                scriptName = ScriptNameHelper.StringToEnum(value);
            }
            else
                scriptName = ScriptName.Unknown;
            
            
            scriptConfidence = scriptConf;

            Logger.LogInformation($"Detected orientation '{orientDeg}', confidence '{orientConf}' and script name '{scriptName}', confidence '{scriptConf}'");
        }
        else
        {
            const string message = "Failed to detect image orientation";
            Logger.LogError(message);
            throw new TesseractException(message);
        }
    }
    #endregion

    #region Recognize
    /// <summary>
    ///     Will perform a recognition of the <see cref="Page"/>
    /// </summary>
    /// <exception cref="InvalidOperationException"></exception>
    internal void Recognize()
    {
        Guard.Verify(SegmentMode != PageSegMode.OsdOnly, "Cannot OCR image when using OSD only page segmentation, please use DetectBestOrientation instead");

        if (_runRecognitionPhase)
            return;

        Logger.LogInformation("Recognizing image");

        var monitorHandle = new HandleRef(this, IntPtr.Zero);

        if (TessApi.Native.BaseApiRecognize(Engine.PoolSafeHandle, monitorHandle) != Constants.False)
        {
            const string message = "Recognition of image failed";
            Logger.LogInformation(message);
            throw new InvalidOperationException(message);
        }

        _runRecognitionPhase = true;

        Logger.LogInformation("Image recognized");
        
        // Now write out the thresholded image if required to do so
        if (!Engine.TryGetBoolVariable("tessedit_write_images", out var tesseditWriteImages) || !tesseditWriteImages)
            return;

        using (ThresholdedImage)
        {
            var filePath = Path.Combine(Environment.CurrentDirectory, "tessinput.tif");
            try
            {
                ThresholdedImage.Save(filePath, ImageFormat.TiffG4);
                Logger.LogInformation($"Successfully saved the thresholded image to '{filePath}'");
            }
            catch (Exception error)
            {
                Logger.LogError($"Failed to save the thresholded image to '{filePath}', error: {error}");
            }
        }
    }
    #endregion

    #region Dispose
    /// <summary>
    ///     Releases the native resources associated with the page.
    /// </summary>
    /// <param name="disposing">true to release managed and unmanaged resources; false to release unmanaged resources only.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            TessApi.Native.BaseApiClear(Engine.PoolSafeHandle);
    }
    #endregion
}