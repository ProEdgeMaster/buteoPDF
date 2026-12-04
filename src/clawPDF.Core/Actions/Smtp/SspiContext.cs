using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace clawSoft.clawPDF.Core.Actions.Smtp
{
    /// <summary>
    ///     Thin wrapper around the Windows SSPI (secur32.dll) client side: it signs in with the credentials of the
    ///     current Windows user (Kerberos ticket or NTLM logon) without ever seeing a password.
    /// </summary>
    internal sealed class SspiContext : IDisposable
    {
        private const int SecpkgCredOutbound = 2;
        private const int SecbufferData = 1;
        private const int SecbufferToken = 2;
        private const int SecbufferPadding = 9;
        private const int SecbufferStream = 10;
        private const int SecbufferVersion = 0;
        private const int SecurityNativeDrep = 0x10;
        private const int SecpkgAttrSizes = 0;
        private const uint SecqopWrapNoEncrypt = 0x80000001;

        private const int IscReqReplayDetect = 0x4;
        private const int IscReqSequenceDetect = 0x8;
        private const int IscReqConfidentiality = 0x10;
        private const int IscReqAllocateMemory = 0x100;
        private const int IscReqConnection = 0x800;
        private const int IscReqMutualAuth = 0x2;
        private const int IscReqIntegrity = 0x10000;

        public const int SecEOk = 0;
        public const int SecIContinueNeeded = 0x00090312;
        public const int SecETargetUnknown = unchecked((int)0x80090303);

        private readonly IntPtr _credential;
        private readonly string _package;
        private IntPtr _context = IntPtr.Zero;
        private bool _disposed;

        public SspiContext(string package, bool mutualAuth)
        {
            _package = package;
            MutualAuth = mutualAuth;
            _credential = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SecHandle)));
            ZeroHandle(_credential);

            // no principal and no auth data: the credentials of the signed-in user are used
            var status = AcquireCredentialsHandle(null, package, SecpkgCredOutbound, IntPtr.Zero, IntPtr.Zero,
                IntPtr.Zero, IntPtr.Zero, _credential, out _);
            if (status != SecEOk)
            {
                Marshal.FreeHGlobal(_credential);
                throw new Win32Exception(status, "AcquireCredentialsHandle(" + package + ") failed");
            }
        }

        public bool MutualAuth { get; }

        /// <summary>True when the security context is fully established.</summary>
        public bool IsComplete { get; private set; }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_context != IntPtr.Zero)
            {
                DeleteSecurityContext(_context);
                Marshal.FreeHGlobal(_context);
                _context = IntPtr.Zero;
            }

            FreeCredentialsHandle(_credential);
            Marshal.FreeHGlobal(_credential);
        }

        /// <summary>
        ///     Runs one step of the handshake. Returns the token for the server (empty if there is none).
        ///     Throws a <see cref="Win32Exception" /> with the SSPI status if the step fails.
        /// </summary>
        public byte[] Step(byte[] input, string target)
        {
            var status = TryStep(input, target, out var output);
            if (status != SecEOk && status != SecIContinueNeeded)
                throw new Win32Exception(status, _package + " could not sign in to " + target);
            return output;
        }

        /// <summary>Like <see cref="Step" /> but returns the status instead of throwing.</summary>
        public int TryStep(byte[] input, string target, out byte[] output)
        {
            output = new byte[0];

            var inBuffer = new SecBuffer { BufferType = SecbufferToken };
            var outBuffer = new SecBuffer { BufferType = SecbufferToken };
            var inDesc = IntPtr.Zero;
            var inArray = IntPtr.Zero;
            var inData = IntPtr.Zero;
            var outDesc = IntPtr.Zero;
            var outArray = IntPtr.Zero;
            var firstCall = _context == IntPtr.Zero;
            var newContext = firstCall ? Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SecHandle))) : _context;

            try
            {
                if (firstCall) ZeroHandle(newContext);

                if (input != null && input.Length > 0)
                {
                    inData = Marshal.AllocHGlobal(input.Length);
                    Marshal.Copy(input, 0, inData, input.Length);
                    inBuffer.cbBuffer = input.Length;
                    inBuffer.pvBuffer = inData;
                    inDesc = BuildDescriptor(new[] { inBuffer }, out inArray);
                }

                outDesc = BuildDescriptor(new[] { outBuffer }, out outArray);

                var flags = IscReqReplayDetect | IscReqSequenceDetect | IscReqConfidentiality | IscReqIntegrity |
                            IscReqAllocateMemory | IscReqConnection;
                if (MutualAuth) flags |= IscReqMutualAuth;

                var status = InitializeSecurityContext(_credential, firstCall ? IntPtr.Zero : _context, target, flags,
                    0, SecurityNativeDrep, inDesc, 0, newContext, outDesc, out _, out _);

                if (firstCall)
                    if (status == SecEOk || status == SecIContinueNeeded)
                        _context = newContext;
                    else
                        Marshal.FreeHGlobal(newContext);

                // read back the output buffer, which Windows allocated
                var result = (SecBuffer)Marshal.PtrToStructure(outArray, typeof(SecBuffer));
                if (result.pvBuffer != IntPtr.Zero)
                {
                    if (result.cbBuffer > 0)
                    {
                        output = new byte[result.cbBuffer];
                        Marshal.Copy(result.pvBuffer, output, 0, result.cbBuffer);
                    }

                    FreeContextBuffer(result.pvBuffer);
                }

                if (status == SecEOk) IsComplete = true;
                return status;
            }
            catch
            {
                if (firstCall && _context == IntPtr.Zero) Marshal.FreeHGlobal(newContext);
                throw;
            }
            finally
            {
                if (inData != IntPtr.Zero) Marshal.FreeHGlobal(inData);
                if (inArray != IntPtr.Zero) Marshal.FreeHGlobal(inArray);
                if (inDesc != IntPtr.Zero) Marshal.FreeHGlobal(inDesc);
                if (outArray != IntPtr.Zero) Marshal.FreeHGlobal(outArray);
                if (outDesc != IntPtr.Zero) Marshal.FreeHGlobal(outDesc);
            }
        }

        /// <summary>Verifies and removes the protection of a message from the server (RFC 4121 wrap token).</summary>
        public byte[] Unwrap(byte[] wrapped)
        {
            var data = Marshal.AllocHGlobal(wrapped.Length);
            var descriptor = IntPtr.Zero;
            var array = IntPtr.Zero;
            try
            {
                Marshal.Copy(wrapped, 0, data, wrapped.Length);
                descriptor = BuildDescriptor(new[]
                {
                    new SecBuffer { cbBuffer = wrapped.Length, BufferType = SecbufferStream, pvBuffer = data },
                    new SecBuffer { cbBuffer = 0, BufferType = SecbufferData, pvBuffer = IntPtr.Zero }
                }, out array);

                var status = DecryptMessage(_context, descriptor, 0, out _);
                if (status != SecEOk) throw new Win32Exception(status, "DecryptMessage failed");

                var plain = (SecBuffer)Marshal.PtrToStructure(
                    IntPtr.Add(array, Marshal.SizeOf(typeof(SecBuffer))), typeof(SecBuffer));
                var result = new byte[plain.cbBuffer];
                if (plain.cbBuffer > 0) Marshal.Copy(plain.pvBuffer, result, 0, plain.cbBuffer);
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(data);
                if (array != IntPtr.Zero) Marshal.FreeHGlobal(array);
                if (descriptor != IntPtr.Zero) Marshal.FreeHGlobal(descriptor);
            }
        }

        /// <summary>Protects a message for the server with integrity only (no encryption).</summary>
        public byte[] Wrap(byte[] message)
        {
            var sizesPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SecPkgContextSizes)));
            var token = IntPtr.Zero;
            var data = IntPtr.Zero;
            var padding = IntPtr.Zero;
            var descriptor = IntPtr.Zero;
            var array = IntPtr.Zero;
            try
            {
                var status = QueryContextAttributes(_context, SecpkgAttrSizes, sizesPtr);
                if (status != SecEOk) throw new Win32Exception(status, "QueryContextAttributes failed");
                var sizes = (SecPkgContextSizes)Marshal.PtrToStructure(sizesPtr, typeof(SecPkgContextSizes));

                token = Marshal.AllocHGlobal(Math.Max(1, sizes.cbSecurityTrailer));
                data = Marshal.AllocHGlobal(Math.Max(1, message.Length));
                padding = Marshal.AllocHGlobal(Math.Max(1, sizes.cbBlockSize));
                Marshal.Copy(message, 0, data, message.Length);

                descriptor = BuildDescriptor(new[]
                {
                    new SecBuffer { cbBuffer = sizes.cbSecurityTrailer, BufferType = SecbufferToken, pvBuffer = token },
                    new SecBuffer { cbBuffer = message.Length, BufferType = SecbufferData, pvBuffer = data },
                    new SecBuffer { cbBuffer = sizes.cbBlockSize, BufferType = SecbufferPadding, pvBuffer = padding }
                }, out array);

                status = EncryptMessage(_context, SecqopWrapNoEncrypt, descriptor, 0);
                if (status != SecEOk) throw new Win32Exception(status, "EncryptMessage failed");

                var size = Marshal.SizeOf(typeof(SecBuffer));
                var parts = new SecBuffer[3];
                var total = 0;
                for (var i = 0; i < 3; i++)
                {
                    parts[i] = (SecBuffer)Marshal.PtrToStructure(IntPtr.Add(array, i * size), typeof(SecBuffer));
                    total += parts[i].cbBuffer;
                }

                // the wrapped message is token + data + padding, one after the other
                var result = new byte[total];
                var offset = 0;
                foreach (var part in parts)
                {
                    if (part.cbBuffer > 0) Marshal.Copy(part.pvBuffer, result, offset, part.cbBuffer);
                    offset += part.cbBuffer;
                }

                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(sizesPtr);
                if (token != IntPtr.Zero) Marshal.FreeHGlobal(token);
                if (data != IntPtr.Zero) Marshal.FreeHGlobal(data);
                if (padding != IntPtr.Zero) Marshal.FreeHGlobal(padding);
                if (array != IntPtr.Zero) Marshal.FreeHGlobal(array);
                if (descriptor != IntPtr.Zero) Marshal.FreeHGlobal(descriptor);
            }
        }

        private static IntPtr BuildDescriptor(SecBuffer[] buffers, out IntPtr array)
        {
            var size = Marshal.SizeOf(typeof(SecBuffer));
            array = Marshal.AllocHGlobal(size * buffers.Length);
            for (var i = 0; i < buffers.Length; i++)
                Marshal.StructureToPtr(buffers[i], IntPtr.Add(array, i * size), false);

            var descriptor = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SecBufferDesc)));
            Marshal.StructureToPtr(new SecBufferDesc
            {
                ulVersion = SecbufferVersion,
                cBuffers = buffers.Length,
                pBuffers = array
            }, descriptor, false);
            return descriptor;
        }

        private static void ZeroHandle(IntPtr handle)
        {
            Marshal.StructureToPtr(new SecHandle(), handle, false);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecHandle
        {
            public IntPtr Lower;
            public IntPtr Upper;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecBuffer
        {
            public int cbBuffer;
            public int BufferType;
            public IntPtr pvBuffer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecBufferDesc
        {
            public int ulVersion;
            public int cBuffers;
            public IntPtr pBuffers;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SecPkgContextSizes
        {
            public int cbMaxToken;
            public int cbMaxSignature;
            public int cbBlockSize;
            public int cbSecurityTrailer;
        }

        [DllImport("secur32.dll", CharSet = CharSet.Unicode, EntryPoint = "AcquireCredentialsHandleW")]
        private static extern int AcquireCredentialsHandle(string principal, string package, int credentialUse,
            IntPtr logonId, IntPtr authData, IntPtr getKeyFn, IntPtr getKeyArgument, IntPtr credential,
            out long expiry);

        [DllImport("secur32.dll", CharSet = CharSet.Unicode, EntryPoint = "InitializeSecurityContextW")]
        private static extern int InitializeSecurityContext(IntPtr credential, IntPtr context, string targetName,
            int contextReq, int reserved1, int targetDataRep, IntPtr input, int reserved2, IntPtr newContext,
            IntPtr output, out int contextAttr, out long expiry);

        [DllImport("secur32.dll")]
        private static extern int DeleteSecurityContext(IntPtr context);

        [DllImport("secur32.dll")]
        private static extern int FreeCredentialsHandle(IntPtr credential);

        [DllImport("secur32.dll")]
        private static extern int FreeContextBuffer(IntPtr buffer);

        [DllImport("secur32.dll")]
        private static extern int QueryContextAttributes(IntPtr context, int attribute, IntPtr buffer);

        [DllImport("secur32.dll")]
        private static extern int EncryptMessage(IntPtr context, uint qop, IntPtr message, int sequenceNumber);

        [DllImport("secur32.dll")]
        private static extern int DecryptMessage(IntPtr context, IntPtr message, int sequenceNumber, out uint qop);
    }
}
