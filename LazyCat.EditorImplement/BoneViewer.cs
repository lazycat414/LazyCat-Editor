using LazyCat.Core;
using LazyCat.Core.GlobalSystem;
using LazyCat.Core.SceneSystems;

namespace LazyCat.EditorImplement
{
    [ManagedSystem(work = RunningMode.DevPlay | RunningMode.Editor, work_on_prefab = true)]
    internal class BoneViewer : SceneSystemBase, IBoneViewer
    {
        protected override bool Disable => RunningMode == RunningMode.Release;

        public BoneViewer(SceneBase scene) : base(scene)
        {

        }

        List<Bone> Bones = [];

        ReadOnlySpan<Bone> IBoneViewer.Bones => Bones.AsSpan();

        public void Add(Bone bone)
        {
            if (Disable) return;

            Bones.Add(bone);
        }


        public override void Update()
        {
          
        }

        public override void Dispose()
        {
            Bones.Clear();

            base.Dispose();
        }
    }
}
