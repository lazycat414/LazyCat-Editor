using LazyCat.Core;
using LazyCat.Core.Animations;
using LazyCat.Core.DB;
using LazyCat.Core.Event;
using LazyCat.Services.Reqs;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Key = System.Windows.Input.Key;

namespace LazyCat.Editor.Controls
{
    /// <summary>
    /// AnimationEditor.xaml 的交互逻辑
    /// </summary>
    public partial class AnimationEditor : UserControl
        , IEventHandler<PlayAnimationFrameRes>
        , IEventHandler<TickEvent>
        , IEventHandler<OpenAnimationEvent>
        , INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public AnimationEditor()
        {
            InitializeComponent();

            DataContext = this;

            Hist.SelectionChanged += Hist_SelectionChanged;

            _tracksView = CollectionViewSource.GetDefaultView(Tracks);
            _tracksView.Filter = WorkTrackFilter;

            EditorShared.EventBus.Reg(this);

            IsVisibleChanged += AnimationEditor_IsVisibleChanged;
             
        }

        private void AnimationEditor_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            var v = (bool)e.NewValue;

            if (v)
            {
               // SharedCom.CMD(new AnimaRecordCMD { mode = 12 });
                EEM.LocalRPC(new AnimaRecordReq { mode = 12 });
            }
            else
            {
                StopRecord();
                //SharedCom.CMD(new AnimaRecordCMD { mode = 13 });
                EEM.LocalRPC(new AnimaRecordReq { mode = 13 });
            }
        }

        ICollectionView _tracksView;

        public int Frame
        {
            get => _Frame;
            set
            {
                _Frame = value;
                //SharedCom.CMD(new AnimaRecordCMD { mode = 3, frame = value });
                EEM.LocalRPC(new AnimaRecordReq { mode = 3, frame = value });
                OnPropertyChanged(nameof(Frame));

            }
        }
        int _Frame;

        // 默认设置为 -1，以确保从第 0 帧开始框选能够正常触发变化
        int _SelectionStart = -1;
        public int SelectionStart
        {
            get => _SelectionStart;
            set
            {
                if (_SelectionStart == value) return;
                _SelectionStart = value;
                if (!_isBoxSelecting) SelectRange();
                OnPropertyChanged(nameof(SelectionStart));
            }
        }

        int _SelectionEnd = -1;
        public int SelectionEnd
        {
            get => _SelectionEnd;
            set
            {
                if (_SelectionEnd == value) return;
                _SelectionEnd = value;
                if (!_isBoxSelecting) SelectRange();
                OnPropertyChanged(nameof(SelectionEnd));
            }
        }

        bool _internal_currentFPS_update = false;

        private int _currentFPS = 30;
        public int CurrentFPS
        {
            get => _currentFPS;
            set
            {
                var new_value = Math.Clamp(value, 1, 120);
                if (_currentFPS == new_value) return;
                _currentFPS = new_value;
                OnPropertyChanged(nameof(CurrentFPS));
                SendMetadataUpdate();
            }
        }

        private int _currentDur = 60;
        public int CurrentDur
        {
            get => _currentDur;
            set
            {
                var new_value = Math.Max(value, 1);
                if (_currentDur == new_value) return;
                _currentDur = new_value;
                OnPropertyChanged(nameof(CurrentDur));
                SendMetadataUpdate();
            }
        }

        private void SendMetadataUpdate()
        {
            if (Hist.SelectedValue is AnimationItem ai)
            {
                tlah_view = new TimeLimitedActionHandler(1000f / CurrentFPS);

                if (_internal_currentFPS_update) return;

                //SharedCom.CMD(new AnimaRecordCMD
                //{
                //    mode = 11,
                //    anima_rid = ai.RID,
                //    fps = CurrentFPS,
                //    dur = CurrentDur
                //});

                EEM.LocalRPC(new AnimaRecordReq
                {
                    mode = 11,
                    anima_rid = ai.RID,
                    fps = CurrentFPS,
                    dur = CurrentDur
                });
            }
        }

        public ObservableCollection<Track> Tracks { get; set; } = new();
        public ObservableCollection<AnimationItem> EditHistory { get; set; } = new();

        RecordingViewData vd = new() { version = -1 };
        bool recording;
        bool playing = false;
        int play_dir = 1;

        readonly HashSet<string> WorkTracks = new HashSet<string>();

        bool WorkTrackFilter(object obj)
        {
            if (obj is Track t)
            {
               // if (WorkTracks.Count == 0) return true;
                return WorkTracks.Contains(t.Path);
            }
            return true;
        }

        private void Hist_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            StopRecord();

            if (Hist.SelectedValue is AnimationItem ai)
            {
                //SharedCom.CMD(new AnimaRecordCMD { mode = 0, anima_rid = ai.RID });
                EEM.LocalRPC(new AnimaRecordReq { mode = 0, anima_rid = ai.RID });
            }
        }

        /// <summary>
        /// 标尺端拖拽选区触发的关键帧选择
        /// </summary>
        void SelectRange()
        {
            if (SelectionStart < 0 || SelectionEnd < 0 || SelectionStart == SelectionEnd)
            {
                if (SelectionStart == SelectionEnd)
                {
                    ClearAllSelection();
                }
                return;
            }

            var min = Math.Min(SelectionStart, SelectionEnd);
            var max = Math.Max(SelectionStart, SelectionEnd);

            foreach (var t in Tracks)
            {
                if (WorkTracks.Count > 0 && !WorkTracks.Contains(t.Path)) continue;

                foreach (var kf in t.Frames)
                {
                    kf.IsSelected = kf.Frame >= min && kf.Frame <= max;
                }
            }
        }

        public void ClearAllSelection()
        {
            foreach (var t in Tracks)
            {
                foreach (var kf in t.Frames)
                {
                    kf.IsSelected = false;
                }
            }
        }

        readonly TimeLimitedActionHandler tlah_record = new TimeLimitedActionHandler(50);
        TimeLimitedActionHandler tlah_view = new TimeLimitedActionHandler(33.3f);

        void View()
        {
            if (Hist.SelectedValue is AnimationItem ai)
            {
                if (EditorShared.SelectNode.IsValid)
                {
                    if (playing)
                    {
                        var max_frame = CurrentDur - 1;

                        var v = Math.Clamp(Frame, 0, max_frame);

                        Frame = Math.Clamp(v + play_dir, 0, max_frame);

                        if (play_dir == -1)
                        {
                            if (Frame == 0)
                            {
                                Frame = max_frame;
                                playing = false;
                            }
                        }
                        else
                        {
                            if (Frame == max_frame)
                            {
                                Frame = 0;
                                playing = false;
                            }
                        }
                    }

                    Socket.Send(new PlayAnimationFrameReq
                    {
                        anime = ai.RID,
                        scene_id = EditorShared.SceneID,
                        node_id = EditorShared.SelectNode,
                        frame = Frame
                    });
                }
            }
        }

        private void OpenAnimation(object sender, RoutedEventArgs e)
        {
            var re = new AssetDialog();
            re.ResourceType = ResourceType.Animation;
            re.Owner = MainWindow.Instance;
            re.ShowDialog();

            OpenAnimation(re.Resource);
        }

        void OpenAnimation(RResource r)
        {
            if (r.rid.IsValid)
            {
                var index = EditHistory.IndexOf(t => t.RID == r.rid);

                if(index!=-1) EditHistory.RemoveAt(index);

                EditHistory.Insert(0, new AnimationItem { Name = r.name, RID = r.rid });
                Hist.SelectedIndex = 0;
            }
        }

        public void ClearHistory()
        {
            EditHistory.Clear();
        }

        private void NewAnimation(object sender, RoutedEventArgs e)
        {
            var path = EEM.SaveTo("NewAnimation", ".res");
            if (string.IsNullOrEmpty(path)) return;

            var fi = new FileInfo(path);

            var req = new ResourceReq { mode=0, type = TypeMapper.Map<Animation>(), path = System.IO.Path.Combine(fi.DirectoryName, fi.Name) };

            if (req.LocalRPCAndWait<ResourceRes>(out var res, out var _))
            {
                if (DB.Resource.Query(res.rid, out var r))
                {
                    EditHistory.Insert(0, new AnimationItem { Name = r.name, RID = r.rid });
                    Hist.SelectedIndex = 0;
                }
            }

            //var cmd = new CreateResourceCMD { type = TypeMaper.Map<Animation>(), path = System.IO.Path.Combine(fi.DirectoryName, fi.Name) };

            //if (cmd.Send().Wait().Success)
            //{
            //    if (DB.Resource.Query(cmd.out_rid, out var r))
            //    {
            //        EditHistory.Insert(0, new AnimationItem { Name = r.name, RID = r.rid });
            //        Hist.SelectedIndex = 0;
            //    }
            //}
        }

        public Visibility VisRecord => !recording ? Visibility.Visible : Visibility.Collapsed;
        public Visibility VisStopRecord => recording ? Visibility.Visible : Visibility.Collapsed;

        void UpdateBtnStates()
        {
            OnPropertyChanged(nameof(VisRecord));
            OnPropertyChanged(nameof(VisStopRecord));
        }

        private void Record(object sender, RoutedEventArgs e)
        {
            if (Hist.SelectedValue is AnimationItem ani)
            {
                var req = new GetRecordableNodesReq { selected_node = EditorShared.SelectNode };

                if (req.LocalRPCAndWait<GetRecordableNodesRes>(out var cmd,out var _))
                {
                    if (cmd.best_node.IsValid)
                    {
                        EEM.LocalRPC(new AnimaRecordReq
                        {
                            mode = 1,
                            node_id = cmd.best_node,
                            scene_id = cmd.scene_id.IsValid ? cmd.scene_id : EditorShared.SceneID
                        });
                    }
                    else if (cmd.nodes != null && cmd.nodes.Length > 1)
                    {
                        // TODO: 弹窗选择
                    }
                    else
                    {
                        GlobalLogger.Error("can not found any animationplay in curr scene", 1564);
                    }
                }

                //var cmd = new GetRecordableNodesCMD { selected_node = EditorShared.SelectNode };
                //SharedCom.CMD(cmd);
                //cmd.Wait();

                //if (cmd.Success)
                //{
                //    if (cmd.out_best_node.IsValid)
                //    {
                //        SharedCom.CMD(new AnimaRecordCMD
                //        {
                //            mode = 1,
                //            node_id = cmd.out_best_node,
                //            scene_id = cmd.out_scene_id.IsValid ? cmd.out_scene_id : EditorShared.SceneID
                //        });
                //    }
                //    else if (cmd.out_nodes != null && cmd.out_nodes.Length > 1)
                //    {
                //        // TODO: 弹窗选择
                //    }
                //    else
                //    {
                //        GlobalLogger.Error("can not found any animationplay in curr scene", 1564);
                //    }
                //}
            }
        }

        private void StopRecord(object sender, RoutedEventArgs e) => StopRecord();

        static void StopRecord()
        {
            //SharedCom.CMD(new AnimaRecordCMD { mode = 2, scene_id = EditorShared.SceneID, node_id = EditorShared.SelectNode });

            EEM.LocalRPC(new AnimaRecordReq { mode = 2, scene_id = EditorShared.SceneID, node_id = EditorShared.SelectNode });
        }

        private void Play(object sender, RoutedEventArgs e)
        {
            if (playing) return;

            playing = true;
            play_dir = 1;
            Frame = 0;

            if (Hist.SelectedValue is AnimationItem ai)
            {
                Socket.Send(new PlayAnimationFrameReq
                {
                    anime = ai.RID,
                    scene_id = EditorShared.SceneID,
                    node_id = EditorShared.SelectNode,
                    frame = Frame
                });
            }
        }

        private void Reverse(object sender, RoutedEventArgs e)
        {
            if (playing) return;
            playing = true;
            play_dir = -1;
            Frame = CurrentDur;

            if (Hist.SelectedValue is AnimationItem ai)
            {
                Socket.Send(new PlayAnimationFrameReq
                {
                    anime = ai.RID,
                    scene_id = EditorShared.SceneID,
                    node_id = EditorShared.SelectNode,
                    frame = Frame
                });
            }
        }

        #region update RecordingViewData

        readonly Dictionary<string, Track> _trackCache = new();
        readonly HashSet<string> _activePaths = new();

        void Handle(RecordingViewData data)
        {
            _activePaths.Clear();

            void SyncTrack(string path, int pathHash, int[] frames, AnimInterpolation interp)
            {
                _activePaths.Add(path);

                if (!_trackCache.TryGetValue(path, out Track track))
                {
                    string name = path;
                    {
                        var b = path.LastIndexOf('>');

                        if (b >= 0)
                        {
                            var len = path.Length - (b + 1);

                            if(len>0)
                            {
                                var n = path.AsSpan().Slice(b + 1, len);

                                name = $"{n} {path}";
                            }
                        }
                    }


                    track = new Track { Path = path, Name = name, PathHash = pathHash, Interpolate = interp };
                    _trackCache[path] = track;

                    int insertIdx = 0;
                    while (insertIdx < Tracks.Count && string.Compare(Tracks[insertIdx].Path, path) < 0)
                        insertIdx++;
                    Tracks.Insert(insertIdx, track);
                }
                else
                {
                    track.Interpolate = interp;
                }

                UpdateKeyFrames(track, frames);
            }

            if (data.V2Tracks != null)
                foreach (var t in data.V2Tracks) SyncTrack(t.Path, t.PathHash, t.Frames, t.Interpolate);

            if (data.V3Tracks != null)
                foreach (var t in data.V3Tracks) SyncTrack(t.Path, t.PathHash, t.Frames, t.Interpolate);

            if (data.V4Tracks != null)
                foreach (var t in data.V4Tracks) SyncTrack(t.Path, t.PathHash, t.Frames, t.Interpolate);

            if (data.FloatTracks != null)
                foreach (var t in data.FloatTracks) SyncTrack(t.Path, t.PathHash, t.Frames, t.Interpolate);

            if (data.RotationTracks != null)
                foreach (var t in data.RotationTracks) SyncTrack(t.Path, t.PathHash, t.Frames, AnimInterpolation.Linear);

            if (data.DiscreteTracks != null)
                foreach (var t in data.DiscreteTracks) SyncTrack(t.Path, t.PathHash, t.Frames, AnimInterpolation.Step);

            if (data.IDTracks != null)
                foreach (var t in data.IDTracks) SyncTrack(t.Path, t.PathHash, t.Frames, AnimInterpolation.Step);

            if (data.StringTracks != null)
                foreach (var t in data.StringTracks) SyncTrack(t.Path, t.PathHash, t.Frames, AnimInterpolation.Step);

            for (int i = Tracks.Count - 1; i >= 0; i--)
            {
                if (!_activePaths.Contains(Tracks[i].Path))
                {
                    _trackCache.Remove(Tracks[i].Path);
                    Tracks.RemoveAt(i);
                }
            }
        }

        // 精准更新关键帧：不直接无脑清除选中，防止打断框选状态
        static void UpdateKeyFrames(Track track, int[] newFrames)
        {
            int newCount = newFrames.Length;
            int oldCount = track.Frames.Count;

            for (int i = 0; i < Math.Min(newCount, oldCount); i++)
            {
                track.Frames[i].frame = newFrames[i];
                track.Frames[i].DT = 0;
            }

            if (newCount > oldCount)
            {
                for (int i = oldCount; i < newCount; i++)
                {
                    track.Frames.Add(new KeyFrameVM { frame = newFrames[i], Path = track.Path });
                }
            }
            else if (oldCount > newCount)
            {
                for (int i = oldCount - 1; i >= newCount; i--)
                {
                    track.Frames.RemoveAt(i);
                }
            }
        }

        #endregion

        #region 核心框选逻辑（Timeline Box Selection）

        private bool _isBoxSelecting = false;
        private Point _boxStartPoint;

        private void Timeline_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 获取相对于时间轴关键帧区域（Column 2）的坐标
            Point canvasPos = e.GetPosition(SelectionCanvas);

            // 若点击发生在左侧轨道名或分割线上，不启动框选
            if (canvasPos.X < 0 || canvasPos.Y < 0) return;

            // Ctrl 键保留用于添加关键帧
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;

            // 如果点击命中关键帧菱形，交由 Keyframe_PreviewMouseDown 负责，不启动框选
            if (e.OriginalSource is DependencyObject dep)
            {
                var kfItem = FindVisualParent<ListBoxItem>(dep);
                if (kfItem != null && kfItem.DataContext is KeyFrameVM)
                {
                    return;
                }
            }

            // 启动框选状态
            _isBoxSelecting = true;
            _boxStartPoint = canvasPos;

            if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                ClearAllSelection();
            }

            Canvas.SetLeft(SelectionBox, _boxStartPoint.X);
            Canvas.SetTop(SelectionBox, _boxStartPoint.Y);
            SelectionBox.Width = 0;
            SelectionBox.Height = 0;
            SelectionBox.Visibility = Visibility.Visible;

            TracksListBox.CaptureMouse();
        }

        private void Timeline_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_isBoxSelecting)
            {
                Point currentPos = e.GetPosition(SelectionCanvas);

                double curX = Math.Max(0, currentPos.X);
                double curY = Math.Max(0, currentPos.Y);

                double x = Math.Min(_boxStartPoint.X, curX);
                double y = Math.Min(_boxStartPoint.Y, curY);
                double width = Math.Abs(curX - _boxStartPoint.X);
                double height = Math.Abs(curY - _boxStartPoint.Y);

                Canvas.SetLeft(SelectionBox, x);
                Canvas.SetTop(SelectionBox, y);
                SelectionBox.Width = width;
                SelectionBox.Height = height;

                if (width > 2 || height > 2)
                {
                    // 计算屏幕像素与时间轴帧数的映射：
                    // 屏幕相对X = (Frame - ruler.ScrollOffset) * ruler.Scale
                    // Frame = (屏幕相对X / ruler.Scale) + ruler.ScrollOffset
                    int frame1 = (int)Math.Round((x / ruler.Scale) + ruler.ScrollOffset);
                    int frame2 = (int)Math.Round(((x + width) / ruler.Scale) + ruler.ScrollOffset);

                    int minFrame = Math.Min(frame1, frame2);
                    int maxFrame = Math.Max(frame1, frame2);

                    _SelectionStart = minFrame;
                    _SelectionEnd = maxFrame;
                    OnPropertyChanged(nameof(SelectionStart));
                    OnPropertyChanged(nameof(SelectionEnd));

                    ApplyBoxSelection(minFrame, maxFrame, y, y + height);
                }
            }
        }

        private void ApplyBoxSelection(int minFrame, int maxFrame, double boxTop, double boxBottom)
        {
            bool hasVerticalFilter = (boxBottom - boxTop) > 10;

            foreach (var track in Tracks)
            {
                if (WorkTracks.Count > 0 && !WorkTracks.Contains(track.Path)) continue;

                bool trackInBox = true;

                if (hasVerticalFilter)
                {
                    var container = TracksListBox.ItemContainerGenerator.ContainerFromItem(track) as FrameworkElement;
                    if (container != null)
                    {
                        try
                        {
                            Point trackPos = container.TranslatePoint(new Point(0, 0), SelectionCanvas);
                            double trackTop = trackPos.Y;
                            double trackBottom = trackTop + container.ActualHeight;

                            if (trackBottom < boxTop || trackTop > boxBottom)
                            {
                                trackInBox = false;
                            }
                        }
                        catch
                        {
                            // 布局过渡态忽略
                        }
                    }
                }

                foreach (var kf in track.Frames)
                {
                    bool inFrameRange = kf.Frame >= minFrame && kf.Frame <= maxFrame;
                    if (trackInBox && inFrameRange)
                    {
                        kf.IsSelected = true;
                    }
                    else if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                    {
                        kf.IsSelected = false;
                    }
                }
            }
        }

        private void Timeline_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isBoxSelecting)
            {
                _isBoxSelecting = false;
                TracksListBox.ReleaseMouseCapture();
                SelectionBox.Visibility = Visibility.Collapsed;

                // 若原地点击未产生框选拖拽，则清空所有选中
                if (SelectionBox.Width < 3 && SelectionBox.Height < 3)
                {
                    ClearAllSelection();
                    _SelectionStart = -1;
                    _SelectionEnd = -1;
                    OnPropertyChanged(nameof(SelectionStart));
                    OnPropertyChanged(nameof(SelectionEnd));
                }
            }
        }

        private static T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            while (child != null)
            {
                if (child is T parent) return parent;
                child = VisualTreeHelper.GetParent(child);
            }
            return null;
        }

        #endregion

        readonly List<KeyFrameVM> selected_kfs = new List<KeyFrameVM>();

        List<KeyFrameVM> GetSelected()
        {
            selected_kfs.Clear();

            foreach (var t in Tracks)
            {
                if (WorkTracks.Count > 0 && !WorkTracks.Contains(t.Path)) continue;
                if (t.Frames == null) continue;

                foreach (var kf in t.Frames)
                {
                    if (kf.IsSelected)
                    {
                        selected_kfs.Add(kf);
                    }
                }
            }

            return selected_kfs;
        }

        static bool IsElementChildOf(DependencyObject element, DependencyObject parent)
        {
            while (element != null)
            {
                if (element == parent) return true;
                element = VisualTreeHelper.GetParent(element);
            }
            return false;
        }

        private void KF_KeyDown(object sender, KeyEventArgs e)
        {
            Point mousePos = Mouse.GetPosition(this);
            HitTestResult result = VisualTreeHelper.HitTest(this, mousePos);

            if (result != null && result.VisualHit != null)
            {
                var hit = result.VisualHit;

                if (IsElementChildOf(hit, ruler))
                {
                    if (e.Key == Key.Insert)
                    {
                        List<KeyFrameToken> kfs = new List<KeyFrameToken>();

                        foreach (var t in Tracks)
                        {
                            if (WorkTracks.Count == 0 || WorkTracks.Contains(t.Path))
                            {
                                kfs.Add(new KeyFrameToken { frame = Frame, path = t.Path });
                            }
                        }

                       // SharedCom.CMD(new AnimaRecordCMD { mode = 10, kfs = kfs.ToArray() });
                        EEM.LocalRPC(new AnimaRecordReq { mode = 10, kfs = kfs.ToArray() });
                        e.Handled = true;
                        return;
                    }
                }
            }

            if (e.Key == Key.Delete)
            {
                var s = GetSelected();
                if (s.Count > 0)
                {
                   // SharedCom.CMD(new AnimaRecordCMD { kfs = s.Select(t => t.ToKFT()).ToArray(), mode = 6 });
                    EEM.LocalRPC(new AnimaRecordReq { kfs = s.Select(t => t.ToKFT()).ToArray(), mode = 6 });
                    e.Handled = true;
                    return;
                }
            }
            else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                var s = GetSelected();
                if (s.Count > 0)
                {
                    //SharedCom.CMD(new AnimaRecordCMD { kfs = s.Select(t => t.ToKFT()).ToArray(), mode = 8 });
                    EEM.LocalRPC(new AnimaRecordReq { kfs = s.Select(t => t.ToKFT()).ToArray(), mode = 8 });
                    SelectionStart = -1;
                    SelectionEnd = -1;
                    e.Handled = true;
                    return;
                }
            }
        }

        private void SelectTrack(object sender, MouseButtonEventArgs e)
        {
            if (e.Source is FrameworkElement fe)
            {
                if (fe.Tag is Track path)
                {
                    foreach (var t in Tracks)
                    {
                        if (t.Path == path.Path)
                        {
                            foreach (var f in t.Frames) f.IsSelected = true;
                        }
                        else
                        {
                            foreach (var f in t.Frames) f.IsSelected = false;
                        }
                    }
                }
            }
        }

        private void TrackNameKeyDown(object sender, KeyEventArgs e)
        {
            if (e.OriginalSource is FrameworkElement fe)
            {
                if (fe.Tag is Track path)
                {
                    if (e.Key == Key.Delete)
                    {
                        //SharedCom.CMD(new AnimaRecordCMD { mode = 5, path = path.Path });
                        EEM.LocalRPC(new AnimaRecordReq { mode = 5, path = path.Path });
                    }
                }
            }
        }

        #region move

        private bool _isDraggingKeyframes = false;
        private int _startFrame;
        private int _lastDelta = 0;

        private void Keyframe_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                var listBoxItem = sender as ListBoxItem;
                if (listBoxItem == null) return;

                if (listBoxItem.DataContext is KeyFrameVM kf)
                {
                    // 若点击未选中的关键帧且未按修饰键，则只选它一个
                    if (!kf.IsSelected && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                    {
                        ClearAllSelection();
                        kf.IsSelected = true;
                    }

                    double mouseX = e.GetPosition(ruler).X;
                    _startFrame = (int)Math.Round((mouseX / ruler.Scale) + ruler.ScrollOffset);

                    _isDraggingKeyframes = true;
                    _lastDelta = 0;

                    Mouse.OverrideCursor = Cursors.Cross;
                    Mouse.Capture(listBoxItem);
                    e.Handled = true;
                }
            }
        }

        private void ListBoxItem_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDraggingKeyframes)
            {
                double currentX = e.GetPosition(ruler).X;
                int currentFrame = (int)Math.Round((currentX / ruler.Scale) + ruler.ScrollOffset);

                int currentDelta = currentFrame - _startFrame;

                _lastDelta = currentDelta;

                var ss = GetSelected();
                foreach (var s in ss)
                {
                    s.DT = _lastDelta;
                }
            }
        }

        private void ListBoxItem_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDraggingKeyframes)
            {
                _isDraggingKeyframes = false;
                Mouse.OverrideCursor = null;
                Mouse.Capture(null);

                double endX = e.GetPosition(ruler).X;
                int endFrame = (int)Math.Round((endX / ruler.Scale) + ruler.ScrollOffset);
                int finalDelta = endFrame - _startFrame;

                if (finalDelta != 0)
                {
                    SubmitMoveRequest(finalDelta);
                }
                else
                {
                    var listBoxItem = sender as ListBoxItem;
                    if (listBoxItem?.DataContext is KeyFrameVM kf)
                    {
                        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                        {
                            kf.IsSelected = !kf.IsSelected;
                        }
                    }
                }
            }
        }

        private void SubmitMoveRequest(int delta)
        {
            var kfs = GetSelected().Select(t => t.ToKFT()).ToArray();
            if (kfs.Length > 0)
            {
                //SharedCom.CMD(new AnimaRecordCMD { mode = 7, delta = delta, kfs = kfs });
                EEM.LocalRPC(new AnimaRecordReq { mode = 7, delta = delta, kfs = kfs });
            }
        }

        #endregion

        private void InterpolationSelector_InterpolationChanged(object sender, RoutedPropertyChangedEventArgs<AnimInterpolation> e)
        {
            if (sender is FrameworkElement fe)
            {
                if (fe.DataContext is Track t)
                {
                    //SharedCom.CMD(new AnimaRecordCMD { mode = 9, path = t.Path, inter = e.NewValue });
                    EEM.LocalRPC(new AnimaRecordReq { mode = 9, path = t.Path, inter = e.NewValue });
                }
            }
        }

        private void Track_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                var listBox = sender as ListBox;
                if (listBox == null || !(listBox.DataContext is Track track)) return;

                Point mousePos = e.GetPosition(listBox);
                int clickedFrame = (int)Math.Round((mousePos.X / ruler.Scale) + ruler.ScrollOffset);
                clickedFrame = Math.Max(0, clickedFrame);

                if (track.Frames.Any(t => t.Frame == clickedFrame)) return;

                AddKeyFrameRequest(track.Path, clickedFrame);
                e.Handled = true;
            }
        }

        void AddKeyFrameRequest(string path, int frame)
        {
            //SharedCom.CMD(new AnimaRecordCMD
            //{
            //    mode = 10,
            //    kfs = [new KeyFrameToken { path = path, frame = frame }]
            //});

            EEM.LocalRPC(new AnimaRecordReq
            {
                mode = 10,
                kfs = [new KeyFrameToken { path = path, frame = frame }]
            });
        }

        #region PlayeAnimationFrameRes

        readonly HashSet<string> _lastWorkTracks = new HashSet<string>();
        void IEventHandler<PlayAnimationFrameRes>.Handle(PlayAnimationFrameRes e)
        {
            if (e.success == false) return;

            bool isChanged = false;

            if (e.work_tarcks == null)
            {
                if (_lastWorkTracks.Count > 0) isChanged = true;
            }
            else
            {
                if (e.work_tarcks.Length != _lastWorkTracks.Count)
                {
                    isChanged = true;
                }
                else
                {
                    foreach (var t in e.work_tarcks)
                    {
                        if (!_lastWorkTracks.Contains(t))
                        {
                            isChanged = true;
                            break;
                        }
                    }
                }
            }

            if (isChanged)
            {
                _lastWorkTracks.Clear();
                if (e.work_tarcks != null)
                {
                    foreach (var t in e.work_tarcks) _lastWorkTracks.Add(t);
                }
                WorkTracks.Clear();
                foreach (var t in _lastWorkTracks) WorkTracks.Add(t);

                _tracksView.Refresh();
            }
        }

        #endregion

        public struct AnimationItem
        {
            public LCID RID { get; set; }
            public string Name { get; set; }
        }

        public class Track : INotifyPropertyChanged
        {
            public string Path { get; set; }
            public int PathHash { get; set; }
            public string Name { get; set; }

            private AnimInterpolation _interpolate;
            public AnimInterpolation Interpolate
            {
                get => _interpolate;
                set { if (_interpolate == value) return; _interpolate = value; OnPropertyChanged(nameof(Interpolate)); }
            }

            public ObservableCollection<KeyFrameVM> Frames { get; set; } = new();

            public event PropertyChangedEventHandler PropertyChanged;
            protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public class KeyFrameVM : INotifyPropertyChanged
        {
            public bool IsSelected
            {
                get => _IsSelected;
                set
                {
                    if (_IsSelected == value) return;
                    _IsSelected = value;
                    OnPropertyChanged(nameof(IsSelected));
                }
            }
            bool _IsSelected;

            public int Frame => frame + DT;

            public int frame
            {
                get => _frame;
                set
                {
                    _frame = value;
                    OnPropertyChanged(nameof(frame));
                    OnPropertyChanged(nameof(Frame));
                }
            }
            int _frame;

            public int DT
            {
                get => _DT;
                set
                {
                    if (value == _DT) return;
                    _DT = value;
                    OnPropertyChanged(nameof(frame));
                    OnPropertyChanged(nameof(Frame));
                }
            }
            int _DT;

            public string Path { get; set; }

            public event PropertyChangedEventHandler PropertyChanged;
            protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

            public KeyFrameToken ToKFT() => new() { frame = frame, path = Path };
        }

        bool _isQuerying = false;

        void IEventHandler<TickEvent>.Handle(TickEvent e)
        {
            if (IsVisible == false) return;

            if (tlah_record && !_isQuerying)
            {
                UpdateBtnStates();
                _isQuerying = true;

                var req = new AnimaRecordReq { mode = 4, version = vd.version };

                Task.Run(() =>
                {
                    try
                    {
                        if (req.LocalRPCAndWait<AnimaRecordRes>(out var res, out var _))
                        {
                            Dispatcher.Invoke(() =>
                            {
                                recording = res.recording;

                                if (res.data.version > 0)
                                {
                                    vd = res.data;
                                    _internal_currentFPS_update = true;
                                    CurrentFPS = vd.FPS;
                                    CurrentDur = vd.Duration;
                                    _internal_currentFPS_update = false;
                                    Handle(vd);
                                }
                            });
                        }
                    }
                    finally
                    {
                        _isQuerying = false;
                    }
                });
            }

            if (tlah_view) View();
        }

        void IEventHandler<OpenAnimationEvent>.Handle(OpenAnimationEvent e)
        {

            MainWindow.Instance.dockingManager.Show("anima_tool", true);//.animation_panel.Show();

            OpenAnimation(e.res);
        }
    }
}