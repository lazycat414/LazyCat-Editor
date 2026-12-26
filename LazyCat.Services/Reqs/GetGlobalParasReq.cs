using LazyCat.Base;
using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Graphic;

namespace LazyCat.Services.Reqs
{
    [HideInEditor]
    public class GetGlobalParasReq : BaseReq
    {

    }

    [HideInEditor]
    public class GetGlobalParasRes : BaseRes, IEvent
    {
        public EPData[] paras;
    }

    internal class HGetGlobalParasReq : BaseReqHandler<GetGlobalParasReq, GetGlobalParasRes>
    {
        protected override GetGlobalParasRes OnHandle(GetGlobalParasReq req)
        {
            return new GetGlobalParasRes
            {
                paras = GlobalShaderParameterService.GetAllVisibleParameters()
            };
        }
    }

    [HideInEditor]
    public class UpdateGlobalParaReq : BaseReq
    {
        public EPData para;

        public BufferType bufferType;

        /// <summary>
        /// 0 update, 1 create, 2 remove 3 save
        /// </summary>
        public byte mode;
    }

    internal class HUpdateGlobalParaReq : BaseReqHandler<UpdateGlobalParaReq>
    {
        protected override BaseRes OnHandle(UpdateGlobalParaReq req)
        {
            switch (req.mode)
            {
                case 0:
                    GlobalShaderParameterService.UpdateParameter(req.para);
                    break;

                case 1:
                    GlobalShaderParameterService.CreateParameter(req.para, req.bufferType);
                    break;

                case 2:
                    GlobalShaderParameterService.RemoveParameter(req.para?.name);
                    break;
                case 3:
                    MDB.Instance.SaveGlobalShaderPara();
                    break;
                default:
                    return Fail($"Unsupported global parameter mode: {req.mode}");
            }

            return Success();
        }
    }


    internal class HGetGlobalShaderParasReq : BaseReqHandler<GetGlobalShaderParasReq, GetGlobalShaderParasRes>
    {
        protected override GetGlobalShaderParasRes OnHandle(GetGlobalShaderParasReq req)
        {
            return new GetGlobalShaderParasRes
            {
                paras = GlobalShaderParameterService.GetAllVisibleParameters2()
            };
        }
    }

    internal class HUpdateGlobalShaderParaReq : BaseReqHandler<UpdateGlobalShaderParaReq>
    {
        protected override BaseRes OnHandle(UpdateGlobalShaderParaReq req)
        {
            switch (req.mode)
            {
                case 0:
                    GlobalShaderParameterService.UpdateParameter2(req);
                    break;

                case 1:
                    GlobalShaderParameterService.CreateParameter2(req);
                    break;

                case 2:
                    GlobalShaderParameterService.RemoveParameter(req.name);
                    break;
                case 3:
                    MDB.Instance.SaveGlobalShaderPara();
                    break;
                default:
                    return Fail($"Unsupported global parameter mode: {req.mode}");
            }

            return Success();
        }
    }




}
