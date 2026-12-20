using System.Reflection;
using MyVoice;

[assembly: AssemblyTitle("MyVoice")]
[assembly: AssemblyProduct("MyVoice")]
[assembly: AssemblyDescription("Offline text-to-speech for Windows")]
[assembly: AssemblyVersion(ProductInfo.Version + ".0")]
[assembly: AssemblyFileVersion(ProductInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(ProductInfo.Version)]

namespace MyVoice
{
    internal static class ProductInfo
    {
        public const string Version = "1.0.0";
    }
}
