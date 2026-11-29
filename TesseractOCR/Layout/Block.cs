using System.Collections.Generic;
using System.Runtime.InteropServices;
using TesseractOCR.Enums;
using TesseractOCR.Interop;

namespace TesseractOCR.Layout;

/// <summary>
///     A single <see cref="Block"/> on the <see cref="Page"/>
/// </summary>
public sealed class Block : EnumeratorBase, IEnumerator<Block>
{
    #region Properties
    /// <summary>
    ///     Returns the current <see cref="Block"/> object
    /// </summary>
    public object Current => this;

    /// <summary>
    ///     Returns the current <see cref="Block"/> object
    /// </summary>
    Block IEnumerator<Block>.Current => this;

    /// <summary>
    ///     All the available <see cref="Paragraphs"/> in this <see cref="Block"/>
    /// </summary>
    public Paragraphs Paragraphs => new(EngineHandleRef, IteratorHandleRef, ImageHandleRef);

    /// <summary>
    ///     Returns the <see cref="PolyBlockType"/>
    /// </summary>
    /// <returns></returns>
    public PolyBlockType BlockType => TessApi.Native.PageIteratorBlockType(IteratorHandleRef);
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates this object
    /// </summary>
    /// <param name="engineHandleRef">A handle reference to the Tesseract engine</param>
    /// <param name="iteratorHandleRef">A handle reference to the page iterator</param>
    /// <param name="imageHandleRef">A handle reference to the <see cref="Pix.Image"/></param>
    internal Block(HandleRef engineHandleRef, HandleRef iteratorHandleRef, HandleRef imageHandleRef)
    {
        EngineHandleRef = engineHandleRef;
        IteratorHandleRef = iteratorHandleRef;
        ImageHandleRef = imageHandleRef;
        PageIteratorLevel = PageIteratorLevel.Block;
    }
    #endregion

    #region MoveNext
    /// <summary>
    ///     Moves to the next <see cref="Block"/> in the <see cref="Blocks"/>
    /// </summary>
    /// <returns><c>true</c> when there is a next <see cref="Block"/>, otherwise <c>false</c></returns>
    public new bool MoveNext()
    {
        if (First)
        {
            First = false;
            return true;
        }

        return base.MoveNext();
    }
    #endregion
}