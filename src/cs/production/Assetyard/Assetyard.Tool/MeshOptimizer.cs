// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

// The library is loaded from its full path, in MeshOptimizer.Load
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]

namespace bottlenoselabs.Assetyard;

/// <summary>
///     The functions of <see href="https://github.com/zeux/meshoptimizer">meshoptimizer</see> that Assetyard calls, from its library in
///     meshoptimizer/ next to Assetyard: each Assetyard package carries its platform's, like bc7enc. Only loaded when there's a model to
///     cook. Each function checks the sizes of what it's given, as the library doesn't.
/// </summary>
internal static unsafe partial class MeshOptimizer
{
    private const string LibraryName = "meshoptimizer";
    private const string PathVariable = "ASSETYARD_MESHOPTIMIZER";

    // The newest format of the vertex codec, and its best and slowest compression
    private const int VertexCodecVersion = 1;
    private const int VertexCodecLevel = 3;

    private static readonly Lazy<bool> LazyIsLoaded = new(Load);

    /// <summary>
    ///     How the exponential filter shares exponents, which trades precision for size: meshopt_EncodeExpMode.
    /// </summary>
    internal enum ExponentMode
    {
        /// <summary>
        ///     Each number has its own exponent: the most precise.
        /// </summary>
        Separate = 0,

        /// <summary>
        ///     The numbers of each vector share one, that of the largest.
        /// </summary>
        SharedVector = 1,

        /// <summary>
        ///     Each component shares one in all vectors, that of the largest: the same precision everywhere, such as for positions.
        /// </summary>
        SharedComponent = 2,

        /// <summary>
        ///     Each number has its own, but at least that of 1: the same precision for numbers from -1 to 1, such as UV coordinates.
        /// </summary>
        Clamped = 3
    }

    /// <summary>
    ///     How the simplifier works: meshopt_SimplifyX.
    /// </summary>
    [Flags]
    internal enum SimplifyOptions : uint
    {
        /// <summary>
        ///     The defaults.
        /// </summary>
        None = 0,

        /// <summary>
        ///     Vertices at the mesh's open edges don't move, so meshes next to each other keep meeting there.
        /// </summary>
        LockBorder = 1 << 0,

        /// <summary>
        ///     Faster, when the triangles use only some of the vertices, such as those of a level of detail.
        /// </summary>
        Sparse = 1 << 1,

        /// <summary>
        ///     The error is a distance, in the units of the positions, and not a part of the mesh's size.
        /// </summary>
        ErrorAbsolute = 1 << 2,

        /// <summary>
        ///     Small parts that aren't connected to the rest can disappear.
        /// </summary>
        Prune = 1 << 3,

        /// <summary>
        ///     Triangles of more even sizes and shapes, which bend better with bones and morph targets.
        /// </summary>
        Regularize = 1 << 4,

        /// <summary>
        ///     The error of attributes, such as normals, counts for no more than that of positions, so it's right for choosing a level
        ///     of detail.
        /// </summary>
        ErrorClamped = 1 << 8
    }

    /// <summary>
    ///     Gets whether the library is loaded, after logging why not, when it isn't there or can't be loaded. The ASSETYARD_MESHOPTIMIZER
    ///     environment variable can point to another one.
    /// </summary>
    public static bool IsLoaded => LazyIsLoaded.Value;

    /// <summary>
    ///     Orders triangles so that the GPU reuses the vertices it just transformed as much as it can.
    /// </summary>
    public static void OptimizeVertexCache(Span<uint> indices, int vertexCount)
    {
        CheckLoaded();
        CheckIndices(indices, vertexCount);
        fixed (uint* indexPointer = indices)
        {
            meshopt_optimizeVertexCache(indexPointer, indexPointer, (nuint)indices.Length, (nuint)vertexCount);
        }
    }

    /// <summary>
    ///     Finds the order of vertices in which the triangles use them, for the GPU to read them in order, and leaves out those that no
    ///     triangle uses.
    /// </summary>
    /// <param name="remap">Where to put each vertex's new index, or <see cref="uint.MaxValue" /> for one that no triangle uses.</param>
    /// <param name="indices">The triangles.</param>
    /// <param name="vertexCount">The number of vertices.</param>
    /// <returns>The number of vertices that the triangles use.</returns>
    public static int OptimizeVertexFetchRemap(
        Span<uint> remap,
        ReadOnlySpan<uint> indices,
        int vertexCount)
    {
        CheckLoaded();
        Check(remap.Length == vertexCount);
        CheckIndices(indices, vertexCount);
        fixed (uint* remapPointer = remap)
        fixed (uint* indexPointer = indices)
        {
            return (int)meshopt_optimizeVertexFetchRemap(remapPointer, indexPointer, (nuint)indices.Length, (nuint)vertexCount);
        }
    }

    /// <summary>
    ///     Makes a version of a mesh with fewer triangles, over the same vertices, that looks as much like it as it can.
    /// </summary>
    /// <param name="destination">Where to put the triangles: as long as <paramref name="indices" />.</param>
    /// <param name="indices">The mesh's triangles.</param>
    /// <param name="positions">The vertices' positions: X, Y and Z of each.</param>
    /// <param name="attributes">More of each vertex that should look the same, such as its normal: the same number for each vertex.</param>
    /// <param name="weights">How much each of the attributes counts, compared to the position.</param>
    /// <param name="targetIndexCount">How many indices it aims for.</param>
    /// <param name="options">How it works.</param>
    /// <param name="error">
    ///     How far the new triangles are from the mesh: a part of its size, or a distance with
    ///     <see cref="SimplifyOptions.ErrorAbsolute" />.
    /// </param>
    /// <returns>The number of indices in <paramref name="destination" />.</returns>
    public static int SimplifyWithAttributes(
        Span<uint> destination,
        ReadOnlySpan<uint> indices,
        ReadOnlySpan<float> positions,
        ReadOnlySpan<float> attributes,
        ReadOnlySpan<float> weights,
        int targetIndexCount,
        SimplifyOptions options,
        out float error)
    {
        CheckLoaded();
        var vertexCount = positions.Length / 3;
        Check(destination.Length >= indices.Length && positions.Length % 3 == 0 && weights.Length <= 32);
        Check(weights.Length == 0 ? attributes.IsEmpty : attributes.Length == vertexCount * weights.Length);
        CheckIndices(indices, vertexCount);
        float resultError;
        fixed (uint* destinationPointer = destination)
        fixed (uint* indexPointer = indices)
        fixed (float* positionPointer = positions)
        fixed (float* attributePointer = attributes)
        fixed (float* weightPointer = weights)
        {
            var count = (int)meshopt_simplifyWithAttributes(
                destinationPointer,
                indexPointer,
                (nuint)indices.Length,
                positionPointer,
                (nuint)vertexCount,
                3 * sizeof(float),
                attributePointer,
                (nuint)(weights.Length * sizeof(float)),
                weightPointer,
                (nuint)weights.Length,
                null,
                (nuint)targetIndexCount,
                float.MaxValue,
                (uint)options,
                &resultError);
            error = resultError;
            return count;
        }
    }

    /// <summary>
    ///     Compresses vertex data with the vertex codec: KHR_meshopt_compression's ATTRIBUTES mode, version 1.
    /// </summary>
    /// <param name="data">The elements, one after the other.</param>
    /// <param name="count">The number of elements.</param>
    /// <param name="stride">The size of each element: a multiple of 4, up to 256.</param>
    /// <param name="level">How hard it tries, from 0 to 3: the codec's level.</param>
    /// <param name="version">The codec's version: 1, or 0 for EXT_meshopt_compression.</param>
    public static byte[] EncodeVertices(
        ReadOnlySpan<byte> data,
        int count,
        int stride,
        int level = VertexCodecLevel,
        int version = VertexCodecVersion)
    {
        CheckLoaded();
        Check(stride is > 0 and <= 256 && stride % 4 == 0 && data.Length == (long)count * stride);
        Check(level is >= 0 and <= 3 && version is 0 or 1);
        var result = new byte[(int)meshopt_encodeVertexBufferBound((nuint)count, (nuint)stride)];
        fixed (byte* resultPointer = result)
        fixed (byte* dataPointer = data)
        {
            var length = meshopt_encodeVertexBufferLevel(
                resultPointer,
                (nuint)result.Length,
                dataPointer,
                (nuint)count,
                (nuint)stride,
                level,
                version);
            return length > 0 ? result.AsSpan(0, (int)length).ToArray() : throw new InvalidOperationException("meshoptimizer couldn't compress vertices.");
        }
    }

    /// <summary>
    ///     Compresses triangles with the index codec: KHR_meshopt_compression's TRIANGLES mode.
    /// </summary>
    public static byte[] EncodeIndices(ReadOnlySpan<uint> indices, int vertexCount)
    {
        CheckLoaded();
        Check(indices.Length % 3 == 0);
        CheckIndices(indices, vertexCount);
        var result = new byte[(int)meshopt_encodeIndexBufferBound((nuint)indices.Length, (nuint)vertexCount)];
        fixed (byte* resultPointer = result)
        fixed (uint* indexPointer = indices)
        {
            var length = meshopt_encodeIndexBuffer(resultPointer, (nuint)result.Length, indexPointer, (nuint)indices.Length);
            return length > 0 ? result.AsSpan(0, (int)length).ToArray() : throw new InvalidOperationException("meshoptimizer couldn't compress indices.");
        }
    }

    /// <summary>
    ///     Compresses a sequence of indices that aren't triangles: KHR_meshopt_compression's INDICES mode.
    /// </summary>
    public static byte[] EncodeIndexSequence(ReadOnlySpan<uint> indices, int vertexCount)
    {
        CheckLoaded();
        CheckIndices(indices, vertexCount);
        var result = new byte[(int)meshopt_encodeIndexSequenceBound((nuint)indices.Length, (nuint)vertexCount)];
        fixed (byte* resultPointer = result)
        fixed (uint* indexPointer = indices)
        {
            var length = meshopt_encodeIndexSequence(resultPointer, (nuint)result.Length, indexPointer, (nuint)indices.Length);
            return length > 0 ? result.AsSpan(0, (int)length).ToArray() : throw new InvalidOperationException("meshoptimizer couldn't compress indices.");
        }
    }

    /// <summary>
    ///     Encodes unit vectors, such as normals, for the OCTAHEDRAL filter: X and Y in <paramref name="bits" /> bits each, 1 in Z, and W as
    ///     it is.
    /// </summary>
    /// <param name="destination">Where to put them: <paramref name="stride" /> bytes for each.</param>
    /// <param name="stride">4, for up to 8 bits, or 8.</param>
    /// <param name="bits">The bits of X and Y.</param>
    /// <param name="vectors">The vectors: X, Y, Z and W of each.</param>
    public static void EncodeOctahedralFilter(
        Span<byte> destination,
        int stride,
        int bits,
        ReadOnlySpan<float> vectors)
    {
        CheckLoaded();
        var count = vectors.Length / 4;
        Check((stride == 4 && bits is >= 2 and <= 8) || (stride == 8 && bits is >= 2 and <= 16));
        Check(vectors.Length % 4 == 0 && destination.Length == count * stride);
        fixed (byte* destinationPointer = destination)
        fixed (float* vectorPointer = vectors)
        {
            meshopt_encodeFilterOct(destinationPointer, (nuint)count, (nuint)stride, bits, vectorPointer);
        }
    }

    /// <summary>
    ///     Encodes unit quaternions, such as rotations, for the QUATERNION filter: 8 bytes for each, with <paramref name="bits" /> bits of
    ///     precision.
    /// </summary>
    public static void EncodeQuaternionFilter(
        Span<byte> destination,
        int bits,
        ReadOnlySpan<float> quaternions)
    {
        CheckLoaded();
        var count = quaternions.Length / 4;
        Check(bits is >= 4 and <= 16 && quaternions.Length % 4 == 0 && destination.Length == count * 8);
        fixed (byte* destinationPointer = destination)
        fixed (float* quaternionPointer = quaternions)
        {
            meshopt_encodeFilterQuat(destinationPointer, (nuint)count, 8, bits, quaternionPointer);
        }
    }

    /// <summary>
    ///     Encodes numbers for the EXPONENTIAL filter: each as an exponent and a mantissa of <paramref name="bits" /> bits, with its sign.
    /// </summary>
    /// <param name="destination">Where to put them: 4 bytes for each number.</param>
    /// <param name="stride">The size of each vector of numbers, which <paramref name="mode" /> can share exponents in.</param>
    /// <param name="bits">The bits of the mantissa, with its sign: up to 24.</param>
    /// <param name="numbers">The numbers.</param>
    /// <param name="mode">How the numbers share exponents.</param>
    public static void EncodeExponentialFilter(
        Span<byte> destination,
        int stride,
        int bits,
        ReadOnlySpan<float> numbers,
        ExponentMode mode)
    {
        CheckLoaded();
        Check(stride is > 0 and <= 256 && stride % 4 == 0 && bits is >= 1 and <= 24);
        Check(numbers.Length * 4 % stride == 0 && destination.Length == numbers.Length * 4);
        fixed (byte* destinationPointer = destination)
        fixed (float* numberPointer = numbers)
        {
            meshopt_encodeFilterExp(destinationPointer, (nuint)(numbers.Length * 4 / stride), (nuint)stride, bits, numberPointer, mode);
        }
    }

    /// <summary>
    ///     Encodes colors for the COLOR filter: red, green and blue as YCoCg with <paramref name="bits" /> bits each, and alpha with one less.
    ///     Cooked models don't use it (see <see cref="MeshEncoding.EncodeColors" />), but models from other tools can: the tests compare
    ///     DNA Engine's decoder with it.
    /// </summary>
    /// <param name="destination">Where to put them: <paramref name="stride" /> bytes for each.</param>
    /// <param name="stride">4, for up to 8 bits, or 8.</param>
    /// <param name="bits">The bits of each color.</param>
    /// <param name="colors">The colors, from 0 to 1: red, green, blue and alpha of each.</param>
    public static void EncodeColorFilter(
        Span<byte> destination,
        int stride,
        int bits,
        ReadOnlySpan<float> colors)
    {
        CheckLoaded();
        var count = colors.Length / 4;
        Check((stride == 4 && bits is >= 2 and <= 8) || (stride == 8 && bits is >= 2 and <= 16));
        Check(colors.Length % 4 == 0 && destination.Length == count * stride);
        fixed (byte* destinationPointer = destination)
        fixed (float* colorPointer = colors)
        {
            meshopt_encodeFilterColor(destinationPointer, (nuint)count, (nuint)stride, bits, colorPointer);
        }
    }

    /// <summary>
    ///     Decompresses vertex data that <see cref="EncodeVertices" /> compressed.
    /// </summary>
    /// <returns>Whether the data was valid.</returns>
    public static bool DecodeVertices(
        Span<byte> destination,
        int count,
        int stride,
        ReadOnlySpan<byte> encoded)
    {
        CheckLoaded();
        Check(destination.Length == count * stride);
        fixed (byte* destinationPointer = destination)
        fixed (byte* encodedPointer = encoded)
        {
            return meshopt_decodeVertexBuffer(destinationPointer, (nuint)count, (nuint)stride, encodedPointer, (nuint)encoded.Length) == 0;
        }
    }

    /// <summary>
    ///     Decompresses triangles that <see cref="EncodeIndices" /> compressed, to indices of 2 or 4 bytes.
    /// </summary>
    /// <returns>Whether the data was valid.</returns>
    public static bool DecodeIndices(
        Span<byte> destination,
        int count,
        int indexSize,
        ReadOnlySpan<byte> encoded)
    {
        CheckLoaded();
        Check(indexSize is 2 or 4 && destination.Length == count * indexSize);
        fixed (byte* destinationPointer = destination)
        fixed (byte* encodedPointer = encoded)
        {
            return meshopt_decodeIndexBuffer(destinationPointer, (nuint)count, (nuint)indexSize, encodedPointer, (nuint)encoded.Length) == 0;
        }
    }

    /// <summary>
    ///     Decompresses indices that <see cref="EncodeIndexSequence" /> compressed, to indices of 2 or 4 bytes.
    /// </summary>
    /// <returns>Whether the data was valid.</returns>
    public static bool DecodeIndexSequence(
        Span<byte> destination,
        int count,
        int indexSize,
        ReadOnlySpan<byte> encoded)
    {
        CheckLoaded();
        Check(indexSize is 2 or 4 && destination.Length == count * indexSize);
        fixed (byte* destinationPointer = destination)
        fixed (byte* encodedPointer = encoded)
        {
            return meshopt_decodeIndexSequence(destinationPointer, (nuint)count, (nuint)indexSize, encodedPointer, (nuint)encoded.Length) == 0;
        }
    }

    /// <summary>
    ///     Decodes the OCTAHEDRAL filter in place.
    /// </summary>
    public static void DecodeOctahedralFilter(Span<byte> data, int stride)
    {
        CheckLoaded();
        Check(stride is 4 or 8 && data.Length % stride == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterOct(dataPointer, (nuint)(data.Length / stride), (nuint)stride);
        }
    }

    /// <summary>
    ///     Decodes the QUATERNION filter in place.
    /// </summary>
    public static void DecodeQuaternionFilter(Span<byte> data)
    {
        CheckLoaded();
        Check(data.Length % 8 == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterQuat(dataPointer, (nuint)(data.Length / 8), 8);
        }
    }

    /// <summary>
    ///     Decodes the EXPONENTIAL filter in place.
    /// </summary>
    public static void DecodeExponentialFilter(Span<byte> data, int stride)
    {
        CheckLoaded();
        Check(stride is > 0 and <= 256 && stride % 4 == 0 && data.Length % stride == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterExp(dataPointer, (nuint)(data.Length / stride), (nuint)stride);
        }
    }

    /// <summary>
    ///     Decodes the COLOR filter in place.
    /// </summary>
    public static void DecodeColorFilter(Span<byte> data, int stride)
    {
        CheckLoaded();
        Check(stride is 4 or 8 && data.Length % stride == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterColor(dataPointer, (nuint)(data.Length / stride), (nuint)stride);
        }
    }

    /// <summary>
    ///     Gets how many vertices the GPU transforms for each triangle, about: from 0.5 at best to 3, when it reuses none.
    /// </summary>
    public static float AnalyzeVertexCache(ReadOnlySpan<uint> indices, int vertexCount)
    {
        CheckLoaded();
        CheckIndices(indices, vertexCount);
        fixed (uint* indexPointer = indices)
        {
            // A cache of 16 vertices, in groups of 64 threads, without a limit for primitive groups: the library's own tests use these
            return meshopt_analyzeVertexCache(indexPointer, (nuint)indices.Length, (nuint)vertexCount, 16, 64, 128).Acmr;
        }
    }

    private static bool Load()
    {
        var fileName = OperatingSystem.IsWindows() ? "meshoptimizer.dll" : OperatingSystem.IsMacOS() ? "libmeshoptimizer.dylib" : "libmeshoptimizer.so";
        var path = Environment.GetEnvironmentVariable(PathVariable);
        if (string.IsNullOrEmpty(path))
        {
            path = Path.Combine(AppContext.BaseDirectory, "meshoptimizer", fileName);
        }

        if (!File.Exists(path))
        {
            Log.Error($"meshoptimizer not found at {path}, and optimizing models' meshes needs it. In the bottlenoselabs/sdk repository, build it with ext/build-meshoptimizer.sh.");
            return false;
        }

        if (!NativeLibrary.TryLoad(path, out var handle))
        {
            Log.Error($"meshoptimizer at {path} can't be loaded, and optimizing models' meshes needs it.");
            return false;
        }

        NativeLibrary.SetDllImportResolver(typeof(MeshOptimizer).Assembly, (name, _, _) => name == LibraryName ? handle : IntPtr.Zero);
        return true;
    }

    private static void CheckLoaded()
    {
        if (!IsLoaded)
        {
            throw new InvalidOperationException("meshoptimizer isn't loaded.");
        }
    }

    // The library writes where it's told and reads what it's given without checking, so a mistake here would corrupt memory
    private static void Check(bool isValid)
    {
        if (!isValid)
        {
            throw new ArgumentException("The sizes given to meshoptimizer don't fit together.");
        }
    }

    private static void CheckIndices(ReadOnlySpan<uint> indices, int vertexCount)
    {
        foreach (var index in indices)
        {
            Check(index < vertexCount);
        }
    }

    [LibraryImport(LibraryName)]
    private static partial void meshopt_optimizeVertexCache(
        uint* destination,
        uint* indices,
        nuint indexCount,
        nuint vertexCount);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_optimizeVertexFetchRemap(
        uint* destination,
        uint* indices,
        nuint indexCount,
        nuint vertexCount);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_simplifyWithAttributes(
        uint* destination,
        uint* indices,
        nuint indexCount,
        float* vertexPositions,
        nuint vertexCount,
        nuint vertexPositionsStride,
        float* vertexAttributes,
        nuint vertexAttributesStride,
        float* attributeWeights,
        nuint attributeCount,
        byte* vertexLock,
        nuint targetIndexCount,
        float targetError,
        uint options,
        float* resultError);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_encodeVertexBufferBound(nuint vertexCount, nuint vertexSize);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_encodeVertexBufferLevel(
        byte* buffer,
        nuint bufferSize,
        void* vertices,
        nuint vertexCount,
        nuint vertexSize,
        int level,
        int version);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_encodeIndexBufferBound(nuint indexCount, nuint vertexCount);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_encodeIndexBuffer(
        byte* buffer,
        nuint bufferSize,
        uint* indices,
        nuint indexCount);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_encodeIndexSequenceBound(nuint indexCount, nuint vertexCount);

    [LibraryImport(LibraryName)]
    private static partial nuint meshopt_encodeIndexSequence(
        byte* buffer,
        nuint bufferSize,
        uint* indices,
        nuint indexCount);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_encodeFilterOct(
        void* destination,
        nuint count,
        nuint stride,
        int bits,
        float* data);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_encodeFilterQuat(
        void* destination,
        nuint count,
        nuint stride,
        int bits,
        float* data);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_encodeFilterExp(
        void* destination,
        nuint count,
        nuint stride,
        int bits,
        float* data,
        ExponentMode mode);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_encodeFilterColor(
        void* destination,
        nuint count,
        nuint stride,
        int bits,
        float* data);

    [LibraryImport(LibraryName)]
    private static partial int meshopt_decodeVertexBuffer(
        void* destination,
        nuint vertexCount,
        nuint vertexSize,
        byte* buffer,
        nuint bufferSize);

    [LibraryImport(LibraryName)]
    private static partial int meshopt_decodeIndexBuffer(
        void* destination,
        nuint indexCount,
        nuint indexSize,
        byte* buffer,
        nuint bufferSize);

    [LibraryImport(LibraryName)]
    private static partial int meshopt_decodeIndexSequence(
        void* destination,
        nuint indexCount,
        nuint indexSize,
        byte* buffer,
        nuint bufferSize);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_decodeFilterOct(
        void* buffer,
        nuint count,
        nuint stride);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_decodeFilterQuat(
        void* buffer,
        nuint count,
        nuint stride);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_decodeFilterExp(
        void* buffer,
        nuint count,
        nuint stride);

    [LibraryImport(LibraryName)]
    private static partial void meshopt_decodeFilterColor(
        void* buffer,
        nuint count,
        nuint stride);

    [LibraryImport(LibraryName)]
    private static partial VertexCacheStatistics meshopt_analyzeVertexCache(
        uint* indices,
        nuint indexCount,
        nuint vertexCount,
        uint cacheSize,
        uint warpSize,
        uint primitiveGroupSize);

    // meshopt_VertexCacheStatistics
    [StructLayout(LayoutKind.Sequential)]
    private readonly struct VertexCacheStatistics
    {
        public readonly uint VerticesTransformed;
        public readonly uint WarpsExecuted;
        public readonly float Acmr;
        public readonly float Atvr;
    }
}
