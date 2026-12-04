using System;

namespace ButeoPDF.Core.Ghostscript.OutputDevices
{
    public class DeviceException : Exception
    {
        public DeviceException(string message, int errorCode)
            : base(message)
        {
            ErrorCode = errorCode;
        }

        public int ErrorCode { get; }
    }
}