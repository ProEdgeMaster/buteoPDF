using ButeoPDF.Core.Settings;

namespace ButeoPDF.Core.Actions
{
    internal interface ICheckable
    {
        ActionResult Check(ConversionProfile profile);
    }
}