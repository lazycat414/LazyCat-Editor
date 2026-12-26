using LazyCat.Core;
using LazyCat.Core.DB;
using LazyCat.Core.Dto;
using LazyCat.Core.Event;
using LazyCat.Core.GlobalSystem;
using LazyCat.Core.Settings;
using LazyCat.Core.UI;
using System.Numerics;

namespace LazyCat.EditorImplement
{

    [ManagedSystem(work = RunningMode.Editor)]
    internal class ModelViewSystem : BasicSystem, IEventHandler<CaptureModelViewEvent>
    {
        CaptureModelViewEvent curr_job;

        int captureIndex = 0;

        bool hasSavedState = false;

        readonly List<(int w, int h, byte[] ba)> temp = [];

        readonly Queue<CaptureModelViewEvent> ped = [];

        static readonly Vector3[] targetEulers = [
            Vector3.Zero,
            new Vector3(0, 180, 0),
            new Vector3(0, -90, 0),
            new Vector3(0, 90, 0),
            new Vector3(-90, 0, 0),
            new Vector3(90, 0, 0)
        ];

        static readonly string[] Names = [
            "Front",
            "Back",
            "Left",
            "Right",
            "Top",
            "Bottom",
        ];

        struct OriginalState
        {
            public Vector3 cam_pos;
            public Vector3 cam_roat;

            public EditorMarkSetting set;
        }

        OriginalState originalState;

 
        void LookAt(SceneBase scene, int index)
        {
            var node = scene.GetNode(curr_job.node_id);
            if (node == null) return;

            var targetEuler = targetEulers[index];

            float focusDistance = CEM.CalculateOptimalFocusDistance(node);
            var targetCameraPos = CEM.CalculateCameraPosition(node.Position, targetEuler, focusDistance);

            EngineShared.EventBus.Publish(new EditorDataEvent
            {
                move_data = new EditorMoveData
                {
                    move = targetCameraPos,
                    roat = targetEuler,
                    mode = 1
                },
                scene_id = curr_job.scene_id,
            });

            var uinode = scene.GetEditorRoot(true);

            var ModelViewLabel = uinode.GetChild("ModelViewLabel");

            if (ModelViewLabel == null)
            {
                ModelViewLabel = uinode.NewChildNode("ModelViewLabel");

                ModelViewLabel.UIElement.PositionType = Core.UI.Yoga.YGPositionType.Absolute;

                ModelViewLabel.UIElement.Poistion = new LVector4(LValue.Undefined(), LValue.Undefined(), LValue.Percent(8), LValue.Percent(8));
                ModelViewLabel.UIElement.Size = new LVector2(LValue.Point(300), LValue.Undefined());

                var new_text = ModelViewLabel.AddComponent<UIText>();

                var font = ResourceManager.Instance.GetDefaultFont().font;

                new_text.Font = font;
                new_text.FontSize = 64;

                new_text.Color = new Vector4(1, 0, 0, 1);
                new_text.AutoHeight = true;
            }

            var text = ModelViewLabel.GetComponent<UIText>();
            text.Text = Names[index];

            ModelViewLabel.ActiveSelf = true;
        }

        bool ini = false;

        void Ini()
        {
            if (ini) return;

            ini = true;

            var font = ResourceManager.Instance.GetDefaultFont().font;

            font.LoadImmediately();

            font.PreRender(string.Concat(Names));
        }

        public override void Update()
        {
            Ini();

            var curr_s = SceneManager.Instance.ActiveScene;

            // 1. 当前没有任务时，尝试从队列取一个新任务（第一帧：保存状态 + LookAt(0)）
            if (curr_job == null)
            {
                if (ped.Count == 0) return;

                curr_job = ped.Dequeue();
                temp.Clear();
                captureIndex = 0;
                hasSavedState = false;

                if (!IsJobContextValid(curr_s))
                {
                    AbortCurrentJob(curr_s);
                    return;
                }

                // 保存原始状态
                var cam = CEM.GetEditorCamera(curr_s);
                if (cam == null)
                {
                    AbortCurrentJob(curr_s);
                    return;
                }

                originalState.cam_pos = cam.Node.LocalPosition;
                originalState.cam_roat = cam.Node.LocalEuler;

                var set = MDB.Instance.Settings.Get<EditorMarkSetting>();
                originalState.set = CEM.DeSerialize<EditorMarkSetting>(CEM.Serialize(set));
                hasSavedState = true;
                MDB.Instance.Settings.Set(new EditorMarkSetting
                {
                    CoordinateAxis = true,
                    Grid = true,
                    GridSize = 0.5f,
                    NodeController = false
                });

                // 第一帧先 LookAt(0)，等待下一帧渲染完成
                LookAt(curr_s,0);
                return;
            }

            // 2. 任务进行中：检查场景或目标节点是否失效
            if (!IsJobContextValid(curr_s))
            {
                AbortCurrentJob(curr_s);
                return;
            }

            // 3. 截图（第 2~7 帧）
            var re = EngineShared.Engine.ScreenShoot();
            temp.Add(re);
            captureIndex++;

            // 还没收齐 6 张，继续 LookAt 下一个角度
            if (captureIndex < targetEulers.Length)
            {
                LookAt(curr_s, captureIndex);
                return;
            }

            // 4. 收集齐 6 张截图，合并并保存结果
            try
            {
                var (final, input_size) = StitchImages(temp, cols: 2, rows: 3);

                var rp = new ResPath($"{CONS.GenDir}/temp/{Guid.NewGuid()}.jpg");
                rp.CreateDir();

                DI.Resolve<IImageCompressor>().SaveAsJpg(final, input_size, curr_job.pixel, rp.fp);

                Publish(new CaptureModelViewResult { path = rp.fp, call_id = curr_job.call_id });
            }
            finally
            {
                // 还原状态并清理任务
                RestoreState(curr_s);
                ResetJob();
            }
        }

        bool IsJobContextValid(SceneBase curr_s)
        {
            if (curr_job == null) return false;
            if (curr_s == null || curr_s.SceneID != curr_job.scene_id) return false;
            if (curr_s.GetNode(curr_job.node_id) == null) return false;
            return true;
        }

        void AbortCurrentJob(SceneBase curr_s)
        {
            var callId = curr_job?.call_id;
            RestoreState(curr_s);
            ResetJob();

            if (!string.IsNullOrEmpty(callId))
            {
                Publish(new CaptureModelViewResult { path = string.Empty, call_id = callId });
            }
        }

        void ResetJob()
        {
            temp.Clear();
            curr_job = null;
            captureIndex = 0;
            hasSavedState = false;
        }

        void RestoreState(SceneBase curr_s)
        {
            if (!hasSavedState) return;

            if (originalState.set != null)
            {
                MDB.Instance.Settings.Set(originalState.set);
            }

            if (curr_s != null && curr_job != null && curr_s.SceneID == curr_job.scene_id)
            {
                EngineShared.EventBus.Publish(new EditorDataEvent
                {
                    move_data = new EditorMoveData
                    {
                        move = originalState.cam_pos,
                        roat = originalState.cam_roat,
                        mode = 1
                    },
                    scene_id = curr_job.scene_id,
                });
            }

            if (curr_s == null) return;

            var uinode = curr_s.GetEditorRoot(true);

            var ModelViewLabel = uinode?.GetChild("ModelViewLabel");

            ModelViewLabel?.ActiveSelf = false;
        }

        /// <summary>
        /// 将 6 张截图按 cols x rows 网格拼接为一张大图（原始像素缓冲）
        /// </summary>
        static (byte[] data, Vector2 size) StitchImages(
            List<(int w, int h, byte[] ba)> images,
            int cols,
            int rows,
            int gap = 10) // 分界线宽度（像素）
        {
            if (images == null || images.Count == 0)
                throw new InvalidOperationException("No screenshots captured.");

            var first = images[0];
            if (first.w <= 0 || first.h <= 0 || first.ba == null || first.ba.Length == 0)
                throw new InvalidOperationException("Invalid screenshot buffer.");

            int bpp = first.ba.Length / (first.w * first.h);
            if (bpp <= 0)
                throw new InvalidOperationException($"Unsupported pixel buffer length: {first.ba.Length} for {first.w}x{first.h}.");

            gap = Math.Max(0, gap);
            int cellW = first.w;
            int cellH = first.h;

            // 只在图片之间留空隙：N 列有 N-1 个间隔
            int totalW = cellW * cols + gap * Math.Max(0, cols - 1);
            int totalH = cellH * rows + gap * Math.Max(0, rows - 1);

            byte[] final = new byte[totalW * totalH * bpp];

            // 可选：如果图片是 4 通道 (RGBA/BGRA)，默认数组全 0 会是“透明”分界线。
            // 如果希望分界线是纯黑/深灰等实色，可以取消下面这段注释：

            if (gap > 0)
            {
                for (int p = 0; p < final.Length; p += bpp)
                {
                    //例如：深灰色(40, 40, 40, 255)
                    final[p] = 0;
                    if (bpp >= 3) { final[p + 1] = 0; final[p + 2] = 0; }
                    if (bpp == 4) { final[p + 3] = 255; } // Alpha 不透明
                }
            }


            for (int i = 0; i < images.Count && i < cols * rows; i++)
            {
                var img = images[i];
                if (img.ba == null || img.w <= 0 || img.h <= 0) continue;

                int col = i % cols;
                int row = i / cols;

                int imgBpp = img.ba.Length / (img.w * img.h);
                if (imgBpp != bpp) continue;

                int srcStride = img.ba.Length / img.h;
                int copyW = Math.Min(img.w, cellW);
                int copyH = Math.Min(img.h, cellH);
                int copyBytes = copyW * bpp;

                // 加上 gap 偏移
                int dstX = col * (cellW + gap);
                int dstY = row * (cellH + gap);

                for (int y = 0; y < copyH; y++)
                {
                    int srcOffset = y * srcStride;
                    int dstOffset = ((dstY + y) * totalW + dstX) * bpp;
                    Buffer.BlockCopy(img.ba, srcOffset, final, dstOffset, copyBytes);
                }
            }

            return (final, new(totalW, totalH));
        }


        public void Handle(CaptureModelViewEvent e)
        {
            if (e.scene_id.IsZero)
            {
                if (SceneManager.Instance.ActiveScene == null) return;

                e.scene_id = SceneManager.Instance.ActiveScene.SceneID;
            }

            ped.Enqueue(e);
        }
    }
}