using System.Text.RegularExpressions;
namespace StructuralDetails.Native
{
    internal static class CadLayers
    {
        // Recognize historical clone prefixes for validation; never rename resources.
        internal static string OriginalName(string name)=>Regex.Replace(name,@"^(?:\$\d+\$)+","");
    }
}
