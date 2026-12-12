using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace VolumetricClouds.Sky
{
    /// <summary>
    /// Asynchronous GPU-to-CPU readback for a 2D RenderTexture on macOS Metal without calling Texture2D.ReadPixels.
    /// </summary>
    /// <remarks>
    /// Unity 5.6 has no AsyncGPUReadback API; Texture2D.ReadPixels flushes the entire Metal command queue and stalls
    /// the main thread for all queued frames (35-42 ms on Apple Silicon in a thunderstorm). Instead, the caller draws
    /// into its RenderTexture on frame N, waits <see cref="DispatchDelayFrames"/> frames so Unity's own in-flight Metal
    /// command buffer for frame N has retired on the GPU, then enqueues a non-blocking MTLBlitCommandEncoder copy from
    /// the underlying id&lt;MTLTexture&gt; into a persistent MTLStorageModeShared MTLBuffer on a dedicated
    /// MTLCommandQueue and polls [cmdBuf status] on subsequent frames until MTLCommandBufferStatusCompleted.
    ///
    /// The underlying id&lt;MTLTexture&gt; pointer is resolved via RenderTexture.GetNativeTexturePtr() once per
    /// RenderTexture instance and cached (retained until <see cref="InvalidateTarget"/> or <see cref="Dispose"/>),
    /// because GetNativeTexturePtr() flushes Unity 5.6's multithreaded render-thread queue on every call.
    ///
    /// Dormant everywhere but Apple Silicon Macs on 64-bit Metal (<see cref="Supported"/> is false; the nested P/Invoke
    /// class is never touched on Windows, Linux, macOS OpenGL or an Intel Mac, which keep ReadPixels). A null handle, an
    /// unexpected size or format, a failed command buffer or an all-zero map makes the caller fall back to ReadPixels
    /// for the rest of the city. A fault INSIDE a native call cannot be caught: it ends the game, so only a Mac run
    /// shows that a change here is safe.
    /// </remarks>
    internal sealed class MetalAsyncReadback : IDisposable
    {
        /// <summary>
        /// Frames between Graphics.Blit and enqueueing the blit copy. Unity 5.6's Metal backend bounds frames in flight
        /// (3), and its render thread can run a frame behind the main thread, so frame N's draw has normally retired
        /// after about 4. That is a margin, not a guarantee: the copy runs on its own command queue, with no event or
        /// fence against Unity's, so a copy made too early would read a half-drawn or cleared map. 6 frames (1.6.2) gives
        /// room for a slow GPU; lightning does not need the map sooner than ~0.1-0.2 s after it was drawn.
        /// </summary>
        public const int DispatchDelayFrames = 6;

        /// <summary>
        /// On Unity 5.6 Metal, Graphics.Blit renders RenderTextures with row 0 already matching
        /// Texture2D.ReadPixels / GetPixels32 row 0 (-z edge); verified 0/147,456 pixel mismatches against ReadPixels.
        /// </summary>
        internal const bool FlipY = false;

        private const ulong MtlPixelFormatRgba8Unorm = 70;
        private const ulong MtlPixelFormatRgba8UnormSrgb = 71;
        private const ulong MtlPixelFormatBgra8Unorm = 80;
        private const ulong MtlPixelFormatBgra8UnormSrgb = 81;
        private const ulong MtlResourceStorageModeShared = 0;
        private const ulong MtlCommandBufferStatusCompleted = 4;
        private const ulong MtlCommandBufferStatusError = 5;

        internal enum PollStatus
        {
            Idle,
            Pending,
            Completed,
            Failed
        }

        // -1 not asked yet, 0 no, 1 yes: the computer does not change while the game runs.
        private static int _supported = -1;

        /// <summary>
        /// An Apple Silicon Mac on 64-bit Metal (the game runs there under Rosetta; its Metal device is named "Apple M1",
        /// "Apple M3 Max" and so on). Intel Macs keep ReadPixels (1.6.2) until this has been run on one.
        /// </summary>
        public static bool Supported
        {
            get
            {
                if (_supported < 0)
                {
                    bool mac = (Application.platform == RuntimePlatform.OSXPlayer ||
                                Application.platform == RuntimePlatform.OSXEditor) &&
                               SystemInfo.graphicsDeviceType == GraphicsDeviceType.Metal &&
                               IntPtr.Size == 8;
                    string device = mac ? SystemInfo.graphicsDeviceName : null;
                    _supported = mac && device != null && device.StartsWith("Apple ", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                }
                return _supported == 1;
            }
        }

        private RenderTexture _cachedTarget;
        private IntPtr _cachedTexture;
        private int _cachedWidth;
        private int _cachedHeight;

        private IntPtr _device;
        private IntPtr _queue;
        private IntPtr _sharedBuffer;
        private int _sharedBufferBytes;
        private IntPtr _commandBuffer;
        private byte[] _staging;
        private int _width;
        private int _height;
        private bool _swapRB;

        public bool InFlight
        {
            get { return _commandBuffer != IntPtr.Zero; }
        }

        /// <summary>
        /// Releases the cached native id&lt;MTLTexture&gt; reference. Must be called before destroying or recreating
        /// the RenderTexture passed to <see cref="BeginBlit"/>.
        /// </summary>
        public void InvalidateTarget()
        {
            if (_cachedTexture != IntPtr.Zero)
            {
                try
                {
                    Native.CallVoid(_cachedTexture, Native.SelRelease);
                }
                catch (Exception)
                {
                    // Best-effort release.
                }
                _cachedTexture = IntPtr.Zero;
            }
            _cachedTarget = null;
            _cachedWidth = 0;
            _cachedHeight = 0;
        }

        /// <summary>
        /// Enqueues a non-blocking Metal blit copy from <paramref name="target"/> into the shared readback buffer.
        /// Must be called after Unity's command buffer that rendered into <paramref name="target"/> has retired.
        /// </summary>
        public bool BeginBlit(RenderTexture target, int expectedWidth, int expectedHeight, out string error)
        {
            error = null;
            if (!Supported)
            {
                error = "Metal async readback is not supported on this platform";
                return false;
            }
            if (_commandBuffer != IntPtr.Zero)
            {
                error = "a Metal readback command buffer is already in flight";
                return false;
            }
            if (target == null || !target.IsCreated())
            {
                error = "RenderTexture is null or not created";
                return false;
            }
            if (expectedWidth <= 0 || expectedHeight <= 0)
            {
                error = "invalid readback dimensions";
                return false;
            }

            try
            {
                if (!EnsureCachedTarget(target, expectedWidth, expectedHeight, out error))
                    return false;

                int byteCount = expectedWidth * expectedHeight * 4;
                IntPtr cmdBuf = Native.GetPtr(_queue, Native.SelCommandBuffer);
                if (cmdBuf == IntPtr.Zero)
                {
                    error = "MTLCommandQueue.commandBuffer returned null";
                    return false;
                }

                IntPtr encoder = Native.GetPtr(cmdBuf, Native.SelBlitCommandEncoder);
                if (encoder == IntPtr.Zero)
                {
                    error = "MTLCommandBuffer.blitCommandEncoder returned null";
                    return false;
                }

                var origin = new Native.MtlUInt3(0UL, 0UL, 0UL);
                var size = new Native.MtlUInt3((ulong)expectedWidth, (ulong)expectedHeight, 1UL);
                Native.CopyTextureToBuffer(
                    encoder,
                    Native.SelCopyFromTextureToBuffer,
                    _cachedTexture,
                    0UL,
                    0UL,
                    origin,
                    size,
                    _sharedBuffer,
                    0UL,
                    (ulong)(expectedWidth * 4),
                    (ulong)byteCount);
                Native.CallVoid(encoder, Native.SelEndEncoding);

                // [queue commandBuffer] is autoreleased (+0); retain before holding across frames.
                Native.GetPtr(cmdBuf, Native.SelRetain);
                _commandBuffer = cmdBuf;
                _width = expectedWidth;
                _height = expectedHeight;

                Native.CallVoid(cmdBuf, Native.SelCommit);
                return true;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        /// <summary>
        /// Non-blocking poll of the in-flight Metal blit command buffer. Returns <see cref="PollStatus.Completed"/>
        /// with decoded <paramref name="pixels"/> once the GPU copy finishes.
        /// </summary>
        public PollStatus TryComplete(out Color32[] pixels, out double copyMs, out string error)
        {
            pixels = null;
            copyMs = 0.0;
            error = null;

            if (_commandBuffer == IntPtr.Zero)
                return PollStatus.Idle;

            try
            {
                ulong status = Native.GetUInt(_commandBuffer, Native.SelStatus);
                if (status >= MtlCommandBufferStatusError)
                {
                    ReleaseCommandBuffer();
                    error = "MTLCommandBuffer finished with error status " + status;
                    return PollStatus.Failed;
                }
                if (status != MtlCommandBufferStatusCompleted)
                    return PollStatus.Pending;

                Stopwatch sw = Stopwatch.StartNew();
                IntPtr contents = Native.GetPtr(_sharedBuffer, Native.SelContents);
                ReleaseCommandBuffer();
                if (contents == IntPtr.Zero)
                {
                    error = "MTLBuffer.contents returned null";
                    return PollStatus.Failed;
                }

                Marshal.Copy(contents, _staging, 0, _sharedBufferBytes);
                pixels = DecodeBufferToColor32(_staging, _width, _height, _swapRB, FlipY);
                copyMs = sw.Elapsed.TotalMilliseconds;
                return PollStatus.Completed;
            }
            catch (Exception e)
            {
                ReleaseCommandBuffer();
                error = e.GetType().Name + ": " + e.Message;
                return PollStatus.Failed;
            }
        }

        /// <summary>
        /// Converts tightly-packed 4-byte texels copied from a Metal buffer into a fresh <see cref="Color32"/> array
        /// matching <see cref="Texture2D.GetPixels32()"/> layout (RGBA channels, row 0 = bottom).
        /// </summary>
        public static Color32[] DecodeBufferToColor32(byte[] raw, int width, int height, bool swapRB, bool flipY)
        {
            int count = width * height;
            var pixels = new Color32[count];
            Color32 c = default(Color32);

            // Populate fields directly instead of calling Color32(r,g,b,a): Mono 2.6.5 does not inline
            // cross-assembly struct constructors into UnityEngine.dll across 147k iterations.
            if (!flipY)
            {
                int src = 0;
                if (swapRB)
                {
                    for (int i = 0; i < count; i++, src += 4)
                    {
                        c.r = raw[src + 2];
                        c.g = raw[src + 1];
                        c.b = raw[src];
                        c.a = raw[src + 3];
                        pixels[i] = c;
                    }
                }
                else
                {
                    for (int i = 0; i < count; i++, src += 4)
                    {
                        c.r = raw[src];
                        c.g = raw[src + 1];
                        c.b = raw[src + 2];
                        c.a = raw[src + 3];
                        pixels[i] = c;
                    }
                }
                return pixels;
            }

            int stride = width * 4;
            if (swapRB)
            {
                for (int y = 0; y < height; y++)
                {
                    int src = (height - 1 - y) * stride;
                    int dstRow = y * width;
                    for (int x = 0; x < width; x++, src += 4)
                    {
                        c.r = raw[src + 2];
                        c.g = raw[src + 1];
                        c.b = raw[src];
                        c.a = raw[src + 3];
                        pixels[dstRow + x] = c;
                    }
                }
            }
            else
            {
                for (int y = 0; y < height; y++)
                {
                    int src = (height - 1 - y) * stride;
                    int dstRow = y * width;
                    for (int x = 0; x < width; x++, src += 4)
                    {
                        c.r = raw[src];
                        c.g = raw[src + 1];
                        c.b = raw[src + 2];
                        c.a = raw[src + 3];
                        pixels[dstRow + x] = c;
                    }
                }
            }

            return pixels;
        }

        private bool EnsureCachedTarget(RenderTexture target, int expectedWidth, int expectedHeight, out string error)
        {
            error = null;
            int byteCount = expectedWidth * expectedHeight * 4;
            if (_cachedTarget == target && _cachedTexture != IntPtr.Zero &&
                _cachedWidth == expectedWidth && _cachedHeight == expectedHeight &&
                _queue != IntPtr.Zero && _sharedBuffer != IntPtr.Zero && _sharedBufferBytes == byteCount)
            {
                return true;
            }

            InvalidateTarget();

            IntPtr texture = target.GetNativeTexturePtr();
            if (texture == IntPtr.Zero)
            {
                error = "GetNativeTexturePtr returned null";
                return false;
            }

            ulong width = Native.GetUInt(texture, Native.SelWidth);
            ulong height = Native.GetUInt(texture, Native.SelHeight);
            if (width != (ulong)expectedWidth || height != (ulong)expectedHeight)
            {
                error = "MTLTexture dimensions " + width + "x" + height + " did not match expected " + expectedWidth + "x" + expectedHeight;
                return false;
            }

            ulong pixelFormat = Native.GetUInt(texture, Native.SelPixelFormat);
            bool swapRB;
            if (pixelFormat == MtlPixelFormatRgba8Unorm || pixelFormat == MtlPixelFormatRgba8UnormSrgb)
            {
                swapRB = false;
            }
            else if (pixelFormat == MtlPixelFormatBgra8Unorm || pixelFormat == MtlPixelFormatBgra8UnormSrgb)
            {
                swapRB = true;
            }
            else
            {
                error = "unsupported MTLPixelFormat " + pixelFormat;
                return false;
            }

            IntPtr device = Native.GetPtr(texture, Native.SelDevice);
            if (device == IntPtr.Zero)
            {
                error = "MTLTexture.device returned null";
                return false;
            }

            if (!EnsureDeviceResources(device, byteCount, out error))
                return false;

            Native.GetPtr(texture, Native.SelRetain);
            _cachedTarget = target;
            _cachedTexture = texture;
            _cachedWidth = expectedWidth;
            _cachedHeight = expectedHeight;
            _swapRB = swapRB;
            return true;
        }

        private bool EnsureDeviceResources(IntPtr device, int byteCount, out string error)
        {
            error = null;
            if (_device != device || _queue == IntPtr.Zero)
            {
                ReleaseDeviceResources();
                IntPtr queue = Native.GetPtr(device, Native.SelNewCommandQueue);
                if (queue == IntPtr.Zero)
                {
                    error = "MTLDevice.newCommandQueue returned null";
                    return false;
                }
                _device = device;
                _queue = queue;
            }

            if (_sharedBuffer == IntPtr.Zero || _sharedBufferBytes != byteCount)
            {
                if (_sharedBuffer != IntPtr.Zero)
                {
                    Native.CallVoid(_sharedBuffer, Native.SelRelease);
                    _sharedBuffer = IntPtr.Zero;
                    _sharedBufferBytes = 0;
                }

                IntPtr buf = Native.NewBuffer(device, Native.SelNewBufferWithLengthOptions, (ulong)byteCount, MtlResourceStorageModeShared);
                if (buf == IntPtr.Zero)
                {
                    error = "MTLDevice.newBufferWithLength:options: returned null";
                    return false;
                }
                _sharedBuffer = buf;
                _sharedBufferBytes = byteCount;
            }

            if (_staging == null || _staging.Length != byteCount)
                _staging = new byte[byteCount];

            return true;
        }

        private void ReleaseCommandBuffer()
        {
            if (_commandBuffer != IntPtr.Zero)
            {
                Native.CallVoid(_commandBuffer, Native.SelRelease);
                _commandBuffer = IntPtr.Zero;
            }
        }

        private void ReleaseDeviceResources()
        {
            if (_sharedBuffer != IntPtr.Zero)
            {
                Native.CallVoid(_sharedBuffer, Native.SelRelease);
                _sharedBuffer = IntPtr.Zero;
                _sharedBufferBytes = 0;
            }
            if (_queue != IntPtr.Zero)
            {
                Native.CallVoid(_queue, Native.SelRelease);
                _queue = IntPtr.Zero;
            }
            _device = IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_commandBuffer != IntPtr.Zero)
            {
                try
                {
                    ulong status = Native.GetUInt(_commandBuffer, Native.SelStatus);
                    if (status < MtlCommandBufferStatusCompleted)
                        Native.CallVoid(_commandBuffer, Native.SelWaitUntilCompleted);
                }
                catch (Exception)
                {
                    // Best-effort drain during teardown.
                }
                ReleaseCommandBuffer();
            }

            InvalidateTarget();

            try
            {
                ReleaseDeviceResources();
            }
            catch (Exception)
            {
                _sharedBuffer = IntPtr.Zero;
                _sharedBufferBytes = 0;
                _queue = IntPtr.Zero;
                _device = IntPtr.Zero;
            }

            _staging = null;
        }

        private static class Native
        {
            private const string ObjCLib = "/usr/lib/libobjc.A.dylib";

            [StructLayout(LayoutKind.Sequential)]
            internal struct MtlUInt3
            {
                public ulong X;
                public ulong Y;
                public ulong Z;

                public MtlUInt3(ulong x, ulong y, ulong z)
                {
                    X = x;
                    Y = y;
                    Z = z;
                }
            }

            internal static readonly IntPtr SelDevice = SelRegisterName("device");
            internal static readonly IntPtr SelPixelFormat = SelRegisterName("pixelFormat");
            internal static readonly IntPtr SelWidth = SelRegisterName("width");
            internal static readonly IntPtr SelHeight = SelRegisterName("height");
            internal static readonly IntPtr SelNewCommandQueue = SelRegisterName("newCommandQueue");
            internal static readonly IntPtr SelNewBufferWithLengthOptions = SelRegisterName("newBufferWithLength:options:");
            internal static readonly IntPtr SelCommandBuffer = SelRegisterName("commandBuffer");
            internal static readonly IntPtr SelBlitCommandEncoder = SelRegisterName("blitCommandEncoder");
            internal static readonly IntPtr SelCopyFromTextureToBuffer = SelRegisterName(
                "copyFromTexture:sourceSlice:sourceLevel:sourceOrigin:sourceSize:toBuffer:destinationOffset:destinationBytesPerRow:destinationBytesPerImage:");
            internal static readonly IntPtr SelEndEncoding = SelRegisterName("endEncoding");
            internal static readonly IntPtr SelCommit = SelRegisterName("commit");
            internal static readonly IntPtr SelStatus = SelRegisterName("status");
            internal static readonly IntPtr SelWaitUntilCompleted = SelRegisterName("waitUntilCompleted");
            internal static readonly IntPtr SelContents = SelRegisterName("contents");
            internal static readonly IntPtr SelRetain = SelRegisterName("retain");
            internal static readonly IntPtr SelRelease = SelRegisterName("release");

            [DllImport(ObjCLib, EntryPoint = "sel_registerName", CharSet = CharSet.Ansi)]
            private static extern IntPtr SelRegisterName(string name);

            [DllImport(ObjCLib, EntryPoint = "objc_msgSend")]
            internal static extern IntPtr GetPtr(IntPtr receiver, IntPtr selector);

            [DllImport(ObjCLib, EntryPoint = "objc_msgSend")]
            internal static extern ulong GetUInt(IntPtr receiver, IntPtr selector);

            [DllImport(ObjCLib, EntryPoint = "objc_msgSend")]
            internal static extern void CallVoid(IntPtr receiver, IntPtr selector);

            [DllImport(ObjCLib, EntryPoint = "objc_msgSend")]
            internal static extern IntPtr NewBuffer(IntPtr device, IntPtr selector, ulong length, ulong options);

            [DllImport(ObjCLib, EntryPoint = "objc_msgSend")]
            internal static extern void CopyTextureToBuffer(
                IntPtr encoder,
                IntPtr selector,
                IntPtr sourceTexture,
                ulong sourceSlice,
                ulong sourceLevel,
                MtlUInt3 sourceOrigin,
                MtlUInt3 sourceSize,
                IntPtr destinationBuffer,
                ulong destinationOffset,
                ulong destinationBytesPerRow,
                ulong destinationBytesPerImage);
        }
    }
}
