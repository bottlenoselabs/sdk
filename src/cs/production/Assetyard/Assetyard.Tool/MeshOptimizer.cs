// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]

namespace bottlenoselabs.Assetyard;

internal static unsafe partial class MeshOptimizer
{
    private const string LibraryName = "meshoptimizer";
    private const string PathVariable = "ASSETYARD_MESHOPTIMIZER";

    private const int VertexCodecVersion = 1;
    private const int VertexCodecLevel = 3;

    private static readonly Lazy<bool> LazyIsLoaded = new(Load);

    internal enum ExponentMode
    {
        Separate = 0,

        SharedVector = 1,

        SharedComponent = 2,

        Clamped = 3
    }

    [Flags]
    internal enum SimplifyOptions : uint
    {
        None = 0,

        LockBorder = 1 << 0,

        Sparse = 1 << 1,

        ErrorAbsolute = 1 << 2,

        Prune = 1 << 3,

        Regularize = 1 << 4,

        ErrorClamped = 1 << 8
    }

    public static bool IsLoaded => LazyIsLoaded.Value;

    public static void OptimizeVertexCache(Span<uint> indices, int vertexCount)
    {
        CheckLoaded();
        CheckIndices(indices, vertexCount);
        fixed (uint* indexPointer = indices)
        {
            meshopt_optimizeVertexCache(indexPointer, indexPointer, (nuint)indices.Length, (nuint)vertexCount);
        }
    }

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

    public static void DecodeOctahedralFilter(Span<byte> data, int stride)
    {
        CheckLoaded();
        Check(stride is 4 or 8 && data.Length % stride == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterOct(dataPointer, (nuint)(data.Length / stride), (nuint)stride);
        }
    }

    public static void DecodeQuaternionFilter(Span<byte> data)
    {
        CheckLoaded();
        Check(data.Length % 8 == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterQuat(dataPointer, (nuint)(data.Length / 8), 8);
        }
    }

    public static void DecodeExponentialFilter(Span<byte> data, int stride)
    {
        CheckLoaded();
        Check(stride is > 0 and <= 256 && stride % 4 == 0 && data.Length % stride == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterExp(dataPointer, (nuint)(data.Length / stride), (nuint)stride);
        }
    }

    public static void DecodeColorFilter(Span<byte> data, int stride)
    {
        CheckLoaded();
        Check(stride is 4 or 8 && data.Length % stride == 0);
        fixed (byte* dataPointer = data)
        {
            meshopt_decodeFilterColor(dataPointer, (nuint)(data.Length / stride), (nuint)stride);
        }
    }

    public static float AnalyzeVertexCache(ReadOnlySpan<uint> indices, int vertexCount)
    {
        CheckLoaded();
        CheckIndices(indices, vertexCount);
        fixed (uint* indexPointer = indices)
        {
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

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct VertexCacheStatistics
    {
        public readonly uint VerticesTransformed;
        public readonly uint WarpsExecuted;
        public readonly float Acmr;
        public readonly float Atvr;
    }
}
