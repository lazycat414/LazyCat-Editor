using LazyCat.Core;
using System.Reflection;

namespace LazyCat.Services
{
    internal class ExReqSet : IExReqSet
    {
        public IEnumerable<Assembly> Assemblies => [typeof(AddComponentReq).Assembly];
    }
}
