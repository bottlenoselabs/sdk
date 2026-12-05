// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

// ReSharper disable IdentifierTypo
/// <summary>
///     Defines how the pixels of a <see cref="Surface" /> or a <see cref="Texture" /> are in memory. For red, green, blue and alpha bytes in this
///     order, as in <see cref="Rgba8U" />, it's <see cref="Abgr8888" />.
/// </summary>
[PublicAPI]
public enum PixelFormat
{
    /// <summary>
    ///     No format, or one that isn't known.
    /// </summary>
    Unknown = 0,

    /// <summary>
    ///     The number of a color in a palette, with 1 bit. The first pixel of a byte is in its lowest bit.
    /// </summary>
    Index1Lsb = 286261504,

    /// <summary>
    ///     The number of a color in a palette, with 1 bit. The first pixel of a byte is in its highest bit.
    /// </summary>
    Index1Msb = 287310080,

    /// <summary>
    ///     The number of a color in a palette, with 2 bits. The first pixel of a byte is in its lowest bits.
    /// </summary>
    Index2Lsb = 470811136,

    /// <summary>
    ///     The number of a color in a palette, with 2 bits. The first pixel of a byte is in its highest bits.
    /// </summary>
    Index2Msb = 471859712,

    /// <summary>
    ///     The number of a color in a palette, with 4 bits. The first pixel of a byte is in its lowest bits.
    /// </summary>
    Index4Lsb = 303039488,

    /// <summary>
    ///     The number of a color in a palette, with 4 bits. The first pixel of a byte is in its highest bits.
    /// </summary>
    Index4Msb = 304088064,

    /// <summary>
    ///     The number of a color in a palette, with 8 bits. See <see cref="Palette" />.
    /// </summary>
    Index8 = 318769153,

    /// <summary>
    ///     Red with 3, green with 3 and blue with 2 bits, from the highest to the lowest bits of a byte.
    /// </summary>
    Rgb332 = 336660481,

    /// <summary>
    ///     Nothing with 4, red with 4, green with 4 and blue with 4 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Xrgb4444 = 353504258,

    /// <summary>
    ///     Nothing with 4, blue with 4, green with 4 and red with 4 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Xbgr4444 = 357698562,

    /// <summary>
    ///     Nothing with 1, red with 5, green with 5 and blue with 5 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Xrgb1555 = 353570562,

    /// <summary>
    ///     Nothing with 1, blue with 5, green with 5 and red with 5 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Xbgr1555 = 357764866,

    /// <summary>
    ///     Alpha with 4, red with 4, green with 4 and blue with 4 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Argb4444 = 355602434,

    /// <summary>
    ///     Red with 4, green with 4, blue with 4 and alpha with 4 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Rgba4444 = 356651010,

    /// <summary>
    ///     Alpha with 4, blue with 4, green with 4 and red with 4 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Abgr4444 = 359796738,

    /// <summary>
    ///     Blue with 4, green with 4, red with 4 and alpha with 4 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Bgra4444 = 360845314,

    /// <summary>
    ///     Alpha with 1, red with 5, green with 5 and blue with 5 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Argb1555 = 355667970,

    /// <summary>
    ///     Red with 5, green with 5, blue with 5 and alpha with 1 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Rgba5551 = 356782082,

    /// <summary>
    ///     Alpha with 1, blue with 5, green with 5 and red with 5 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Abgr1555 = 359862274,

    /// <summary>
    ///     Blue with 5, green with 5, red with 5 and alpha with 1 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Bgra5551 = 360976386,

    /// <summary>
    ///     Red with 5, green with 6 and blue with 5 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Rgb565 = 353701890,

    /// <summary>
    ///     Blue with 5, green with 6 and red with 5 bits, from the highest to the lowest bits of a <c>ushort</c>.
    /// </summary>
    Bgr565 = 357896194,

    /// <summary>
    ///     Red, green and blue, in this order, with 1 byte each.
    /// </summary>
    Rgb24 = 386930691,

    /// <summary>
    ///     Blue, green and red, in this order, with 1 byte each.
    /// </summary>
    Bgr24 = 390076419,

    /// <summary>
    ///     Nothing, red, green and blue with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are blue,
    ///     green, red and nothing on all usual computers.
    /// </summary>
    Xrgb8888 = 370546692,

    /// <summary>
    ///     Red, green, blue and nothing with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are nothing,
    ///     blue, green and red on all usual computers.
    /// </summary>
    Rgbx8888 = 371595268,

    /// <summary>
    ///     Nothing, blue, green and red with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are red,
    ///     green, blue and nothing on all usual computers.
    /// </summary>
    Xbgr8888 = 374740996,

    /// <summary>
    ///     Blue, green, red and nothing with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are nothing,
    ///     red, green and blue on all usual computers.
    /// </summary>
    Bgrx8888 = 375789572,

    /// <summary>
    ///     Alpha, red, green and blue with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are blue, green,
    ///     red and alpha on all usual computers.
    /// </summary>
    Argb8888 = 372645892,

    /// <summary>
    ///     Red, green, blue and alpha with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are alpha, blue,
    ///     green and red on all usual computers.
    /// </summary>
    Rgba8888 = 373694468,

    /// <summary>
    ///     Alpha, blue, green and red with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are red, green,
    ///     blue and alpha on all usual computers.
    /// </summary>
    Abgr8888 = 376840196,

    /// <summary>
    ///     Blue, green, red and alpha with 8 bits each, from the highest to the lowest bits of a <c>uint</c>. In memory, the bytes are alpha, red,
    ///     green and blue on all usual computers.
    /// </summary>
    Bgra8888 = 377888772,

    /// <summary>
    ///     Nothing with 2, red with 10, green with 10 and blue with 10 bits, from the highest to the lowest bits of a <c>uint</c>.
    /// </summary>
    Xrgb2101010 = 370614276,

    /// <summary>
    ///     Nothing with 2, blue with 10, green with 10 and red with 10 bits, from the highest to the lowest bits of a <c>uint</c>.
    /// </summary>
    Xbgr2101010 = 374808580,

    /// <summary>
    ///     Alpha with 2, red with 10, green with 10 and blue with 10 bits, from the highest to the lowest bits of a <c>uint</c>.
    /// </summary>
    Argb2101010 = 372711428,

    /// <summary>
    ///     Alpha with 2, blue with 10, green with 10 and red with 10 bits, from the highest to the lowest bits of a <c>uint</c>.
    /// </summary>
    Abgr2101010 = 376905732,

    /// <summary>
    ///     Red, green and blue, in this order, with 16 bits each.
    /// </summary>
    Rgb48 = 403714054,

    /// <summary>
    ///     Blue, green and red, in this order, with 16 bits each.
    /// </summary>
    Bgr48 = 406859782,

    /// <summary>
    ///     Red, green, blue and alpha, in this order, with 16 bits each.
    /// </summary>
    Rgba64 = 404766728,

    /// <summary>
    ///     Alpha, red, green and blue, in this order, with 16 bits each.
    /// </summary>
    Argb64 = 405815304,

    /// <summary>
    ///     Blue, green, red and alpha, in this order, with 16 bits each.
    /// </summary>
    Bgra64 = 407912456,

    /// <summary>
    ///     Alpha, blue, green and red, in this order, with 16 bits each.
    /// </summary>
    Abgr64 = 408961032,

    /// <summary>
    ///     Red, green and blue, in this order, with 16 bits each as floating point numbers.
    /// </summary>
    Rgb48Float = 437268486,

    /// <summary>
    ///     Blue, green and red, in this order, with 16 bits each as floating point numbers.
    /// </summary>
    Bgr48Float = 440414214,

    /// <summary>
    ///     Red, green, blue and alpha, in this order, with 16 bits each as floating point numbers.
    /// </summary>
    Rgba64Float = 438321160,

    /// <summary>
    ///     Alpha, red, green and blue, in this order, with 16 bits each as floating point numbers.
    /// </summary>
    Argb64Float = 439369736,

    /// <summary>
    ///     Blue, green, red and alpha, in this order, with 16 bits each as floating point numbers.
    /// </summary>
    Bgra64Float = 441466888,

    /// <summary>
    ///     Alpha, blue, green and red, in this order, with 16 bits each as floating point numbers.
    /// </summary>
    Abgr64Float = 442515464,

    /// <summary>
    ///     Red, green and blue, in this order, with 32 bits each as floating point numbers.
    /// </summary>
    Rgb96Float = 454057996,

    /// <summary>
    ///     Blue, green and red, in this order, with 32 bits each as floating point numbers.
    /// </summary>
    Bgr96Float = 457203724,

    /// <summary>
    ///     Red, green, blue and alpha, in this order, with 32 bits each as floating point numbers.
    /// </summary>
    Rgba128Float = 455114768,

    /// <summary>
    ///     Alpha, red, green and blue, in this order, with 32 bits each as floating point numbers.
    /// </summary>
    Argb128Float = 456163344,

    /// <summary>
    ///     Blue, green, red and alpha, in this order, with 32 bits each as floating point numbers.
    /// </summary>
    Bgra128Float = 458260496,

    /// <summary>
    ///     Alpha, blue, green and red, in this order, with 32 bits each as floating point numbers.
    /// </summary>
    Abgr128Float = 459309072,

    /// <summary>
    ///     YUV, as many videos have it: first all Y, then V, then U. V and U have one value for 2 by 2 pixels.
    /// </summary>
    Yv12 = 842094169,

    /// <summary>
    ///     YUV, as many videos have it: first all Y, then U, then V. U and V have one value for 2 by 2 pixels.
    /// </summary>
    Iyuv = 1448433993,

    /// <summary>
    ///     YUV, with 4 bytes for 2 pixels next to each other: Y, U, Y and V.
    /// </summary>
    Yuy2 = 844715353,

    /// <summary>
    ///     YUV, with 4 bytes for 2 pixels next to each other: U, Y, V and Y.
    /// </summary>
    Uyvy = 1498831189,

    /// <summary>
    ///     YUV, with 4 bytes for 2 pixels next to each other: Y, V, Y and U.
    /// </summary>
    Yvyu = 1431918169,

    /// <summary>
    ///     YUV: first all Y, then pairs of U and V, one for 2 by 2 pixels. Many cameras and video decoders have it.
    /// </summary>
    Nv12 = 842094158,

    /// <summary>
    ///     YUV: first all Y, then pairs of V and U, one for 2 by 2 pixels.
    /// </summary>
    Nv21 = 825382478,

    /// <summary>
    ///     As <see cref="Nv12" />, with 10 bits in 16 for each value, such as for HDR videos.
    /// </summary>
    P010 = 808530000,

    /// <summary>
    ///     A video's texture on Android.
    /// </summary>
    ExternalOes = 542328143,

    /// <summary>
    ///     Motion JPEG: each image is a JPEG file. Some cameras have it.
    /// </summary>
    Mjpg = 1196444237
}
