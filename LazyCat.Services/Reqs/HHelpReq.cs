using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.GlobalSystem;
using Environment = System.Environment;

namespace LazyCat.Services.Reqs
{
    internal class HHelpReq : BaseReqHandler<HelpReq, HelpRes>
    {

        protected override HelpRes OnHandle(HelpReq cmd)
        {
            if (!string.IsNullOrWhiteSpace(cmd.name))
            {
                var doc = XmlDocReader.SearchDoc(cmd.name);

                if (!string.IsNullOrEmpty(doc))
                {
                    return new HelpRes { help = doc };
                }
            }
            else
            {
                var name = string.Join(Environment.NewLine, ReqHandleSystem.Instance.Supported.Where(t => t.GetAttribute<HideInEditorAttribute>() == null).Select(t => $"{t.Name} {XmlDocReader.GetSummary(t)}"));

                return new HelpRes
                {
                    help = name
                };
            }

            return Fail($"{cmd.name} not exist");
        }
    }




}
