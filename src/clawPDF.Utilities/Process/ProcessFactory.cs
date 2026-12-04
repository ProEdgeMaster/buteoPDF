using System.Diagnostics;

namespace ButeoPDF.Utilities.Process
{
    public class ProcessWrapperFactory
    {
        public virtual ProcessWrapper BuildProcessWrapper(ProcessStartInfo startInfo)
        {
            return new ProcessWrapper(startInfo);
        }
    }
}