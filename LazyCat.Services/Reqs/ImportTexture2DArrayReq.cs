using LazyCat.Core;
using LazyCat.Core.Event;

namespace LazyCat.Services.Reqs
{

    internal class HImportTexture2DArrayReqReq : BaseReqHandler<ImportTexture2DArrayReq>
    {
        protected override BaseRes OnHandle(ImportTexture2DArrayReq cmd)
        {
            var job = new ImportJob
            {
                paths = cmd.urls.Split(','),
                save_path = cmd.save,
                size = cmd.size,
                type = 5
            };

            if (cmd.sync)
            {
                IAssetManager.Instance.Import(job);
            }
            else
            {
                EngineShared.EventBus.Publish(new ImportEvent
                {
                    job = job
                });
            }

            return Success();
        }
    }

    internal class HImportTexture2DReq : BaseReqHandler<ImportTexture2DReq>
    {
        protected override BaseRes OnHandle(ImportTexture2DReq cmd)
        {
            var job = new ImportJob
            {
                path = cmd.path,
                save_path = cmd.save,
                type = 0
            };

            if (cmd.sync)
            {
                IAssetManager.Instance.Import(job);
            }
            else
            {
                EngineShared.EventBus.Publish(new ImportEvent
                {
                    job = job
                });
            }

            return Success();
        }
    }

    internal class HImportAudioReq : BaseReqHandler<ImportAudioReq>
    {
        protected override BaseRes OnHandle(ImportAudioReq cmd)
        {
            var job = new ImportJob
            {
                path = cmd.path,
                save_path = cmd.save,
                type = 1
            };

            if (cmd.sync)
            {
                IAssetManager.Instance.Import(job);
            }
            else
            {
                EngineShared.EventBus.Publish(new ImportEvent
                {
                    job = job
                });
            }

            return Success();
        }
    }

    internal class HImportSkyboxReq : BaseReqHandler<ImportSkyboxReq>
    {
        protected override BaseRes OnHandle(ImportSkyboxReq cmd)
        {
            var job = new ImportJob
            {
                paths = cmd.urls.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                save_path = cmd.save,
                ibl = cmd.ibl,
                type = 2
            };

            if (cmd.sync)
            {
                IAssetManager.Instance.Import(job);
            }
            else
            {
                EngineShared.EventBus.Publish(new ImportEvent
                {
                    job = job
                });
            }

            return Success();
        }
    }

    internal class HImportMeshReq : BaseReqHandler<ImportMeshReq>
    {
        protected override BaseRes OnHandle(ImportMeshReq cmd)
        {
            var job = new ImportJob
            {
                path = cmd.path,
                save_path = cmd.save_dir,
                mesh_optimize_target_error = cmd.mesh_optimize_target_error,
                type = 3
            };

            if (cmd.sync)
            {
                IAssetManager.Instance.Import(job);
            }
            else
            {
                EngineShared.EventBus.Publish(new ImportEvent
                {
                    job = job
                });
            }

            return Success();
        }
    }

    internal class HImportFontReq : BaseReqHandler<ImportFontReq>
    {
        protected override BaseRes OnHandle(ImportFontReq cmd)
        {
            var job = new ImportJob
            {
                path = cmd.path,
                save_path = cmd.save,
                type = 4
            };

            if (cmd.sync)
            {
                IAssetManager.Instance.Import(job);
            }
            else
            {
                EngineShared.EventBus.Publish(new ImportEvent
                {
                    job = job
                });
            }

            return Success();
        }
    }

    internal class HSimplifyMeshReq : BaseReqHandler<SimplifyMeshReq>
    {
        protected override BaseRes OnHandle(SimplifyMeshReq cmd)
        {
            var job = new ImportJob
            {
                rid = cmd.rid,
                mesh_optimize_target_error = cmd.mesh_optimize_target_error,
                type = 6
            };

            if (cmd.sync)
            {
                IAssetManager.Instance.Import(job);
            }
            else
            {
                EngineShared.EventBus.Publish(new ImportEvent
                {
                    job = job
                });
            }

            return Success();
        }
    }
}
