using LazyCat.Core;

namespace LazyCat.Services.Reqs
{

    internal class HDocReq : BaseReqHandler<DocReq, DocRes>
    {
        protected override DocRes OnHandle(DocReq cmd)
        {
            if (!string.IsNullOrWhiteSpace(cmd.t))
            {
                Type type = TypeMapper.Map(cmd.t);

                if (type == null)
                {
                    type = TypeMapper.Search(cmd.t);
                }

                if (type != null)
                {
                    // 优先使用包含基类继承链的文档查询，查不到再回退原搜索
                    var doc = XmlDocReader.SearchDocWithBase(type)
                              ?? XmlDocReader.SearchDoc(cmd.t);

                    if (!string.IsNullOrEmpty(doc))
                    {
                        return new DocRes { doc = doc };
                    }
                }
            }

            return Fail("doc not found");
        }
    }
}
