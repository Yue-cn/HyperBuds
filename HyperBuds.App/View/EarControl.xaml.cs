using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HyperBuds.Core.Accessory;
using HyperBuds.Core.Accessory.ANC;
using HyperBuds.Core.Accessory.DeviceAttr;
using HyperBuds.Core.Accessory.DeviceConfig;
using HyperBuds.Core.Accessory.DeviceStatus;
using HyperBuds.Core.Rcsp;

namespace HyperBuds.App.View
{
    /// <summary>
    /// EarControl.xaml 的交互逻辑：单只耳机卡片，负责建立 RCSP 会话、拉取设备数据并下发降噪指令。
    /// </summary>
    public partial class EarControl : UserControl
    {
        /// <summary>
        /// 设备名称属性，绑定到标题文本。
        /// </summary>
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(
                nameof(Title),
                typeof(string),
                typeof(EarControl),
                new PropertyMetadata(string.Empty));

        /// <summary>
        /// 当前降噪模式属性，与三个 RadioButton 双向同步；赋值时会触发一次下发。
        /// </summary>
        public static readonly DependencyProperty AncModeProperty =
            DependencyProperty.Register(
                nameof(AncMode),
                typeof(AncMode),
                typeof(EarControl),
                new FrameworkPropertyMetadata(
                    AncMode.Close,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnAncModeChanged));

        /// <summary>
        /// 连接状态文本属性，用于界面显示「已连接」「连接中」等提示。
        /// </summary>
        public static readonly DependencyProperty StatusTextProperty =
            DependencyProperty.Register(
                nameof(StatusText),
                typeof(string),
                typeof(EarControl),
                new PropertyMetadata("未连接"));

        /// <summary>
        /// ANC 操作区是否可用。只在认证通过的会话上置 true，
        /// 避免未连接时用户点降噪但命令无处下发。
        /// </summary>
        public static readonly DependencyProperty IsAncEnabledProperty =
            DependencyProperty.Register(
                nameof(IsAncEnabled),
                typeof(bool),
                typeof(EarControl),
                new PropertyMetadata(false));

        /// <summary>
        /// 当前降噪档位属性，与 Slider 双向同步；仅降噪模式下可改，赋值时会触发一次下发。
        /// 用 int 而不是 AncLevel 枚举，因为 Slider 的 Value 是 double/int，
        /// 中间多一层枚举会让 XAML 绑定需要额外转换器。
        /// </summary>
        public static readonly DependencyProperty AncLevelProperty =
            DependencyProperty.Register(
                nameof(AncLevel),
                typeof(int),
                typeof(EarControl),
                new FrameworkPropertyMetadata(
                    1,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnAncLevelChanged,
                    CoerceAncLevel));

        /// <summary>
        /// 是否是 Redmi 品牌设备。为 true 时标题区显示 Redmi 图标，替代被截去的品牌文字。
        /// </summary>
        public static readonly DependencyProperty IsRedmiProperty =
            DependencyProperty.Register(
                nameof(IsRedmi),
                typeof(bool),
                typeof(EarControl),
                new PropertyMetadata(false));

        /// <summary>
        /// 档位滑块是否可用的只读属性键。档位只在降噪模式有意义，
        /// 通透与关闭下拖动它只会让设备收到无效命令。
        /// </summary>
        private static readonly DependencyPropertyKey IsAncLevelEnabledPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(IsAncLevelEnabled),
                typeof(bool),
                typeof(EarControl),
                new PropertyMetadata(false));

        /// <summary>
        /// <see cref="IsAncLevelEnabledPropertyKey"/> 的公开版本，供 XAML 绑定。
        /// </summary>
        public static readonly DependencyProperty IsAncLevelEnabledProperty =
            IsAncLevelEnabledPropertyKey.DependencyProperty;

        /// <summary>目标设备 MAC 地址，会话建立后用于 Connect。</summary>
        private readonly string _macAddress;

        /// <summary>RCSP 会话实例；连接成功后非 null，断开或释放后置回 null。</summary>
        private MobileAccessory? _accessory;

        /// <summary>用来在关闭卡片时取消后台监听循环。</summary>
        private CancellationTokenSource? _listenCts;

        /// <summary>
        /// 抑制标志：设备回执同步 AncMode 时置位，使 <see cref="OnAncModeChanged"/> 跳过下发，
        /// 否则「回执 → 改属性 → 再下发」会互相触发形成死循环。
        /// </summary>
        private bool _suppressAncDispatch;

        /// <summary>
        /// 标题被点击时触发，由上层决定导航到哪一页（本控件不负责导航）。
        /// </summary>
        public event EventHandler? TitleClicked;

        /// <summary>
        /// 绑定目标设备并初始化界面。
        /// </summary>
        /// <param name="macAddress">目标设备 MAC 地址，格式如 <c>20:3B:34:6C:ED:81</c>；传空串表示仅作展示不连接。</param>
        public EarControl(string macAddress)
        {
            _macAddress = macAddress;
            InitializeComponent();
        }

        /// <summary>
        /// 设备名称，显示在卡片标题处。
        /// </summary>
        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        /// <summary>
        /// 当前选中的降噪模式；用户点击 RadioButton 时回写到本属性。
        /// </summary>
        public AncMode AncMode
        {
            get => (AncMode)GetValue(AncModeProperty);
            set => SetValue(AncModeProperty, value);
        }

        /// <summary>
        /// 连接状态提示文本，显示在卡片中部。
        /// </summary>
        public string StatusText
        {
            get => (string)GetValue(StatusTextProperty);
            set => SetValue(StatusTextProperty, value);
        }

        /// <summary>
        /// ANC 操作区是否可用；绑定到降噪按钮容器的 IsEnabled。
        /// </summary>
        public bool IsAncEnabled
        {
            get => (bool)GetValue(IsAncEnabledProperty);
            set => SetValue(IsAncEnabledProperty, value);
        }

        /// <summary>
        /// 当前降噪档位（0=浅、1=中、2=深），绑定到档位滑块。
        /// </summary>
        public int AncLevel
        {
            get => (int)GetValue(AncLevelProperty);
            set => SetValue(AncLevelProperty, value);
        }

        /// <summary>
        /// 把外部传入的档位值收敛到 0..2，防止 Slider 步长异常或代码误赋值造成越界。
        /// </summary>
        /// <param name="d">被改动的依赖对象。</param>
        /// <param name="baseValue">外部赋入的原始值。</param>
        /// <returns>落在 0..2 区间的档位值。</returns>
        private static object CoerceAncLevel(DependencyObject d, object baseValue)
        {
            return Math.Clamp((int)baseValue, 0, 2);
        }

        /// <summary>
        /// 把 0/1/2 的滑块位置映射为协议侧档位枚举：0=>浅(Low)、1=>中(Medium)、2=>深(High)。
        /// </summary>
        /// <param name="level">滑块位置值。</param>
        /// <returns>对应的 <see cref="HyperBuds.Core.Accessory.ANC.AncLevel"/>。</returns>
        /// <remarks>
        /// 这里必须写全限定名：本类有同名实例属性 <see cref="AncLevel"/>，
        /// 直接写 <c>AncLevel.Low</c> 会被解析成实例成员而报 CS0120。
        /// </remarks>
        private static HyperBuds.Core.Accessory.ANC.AncLevel MapLevel(int level) => level switch
        {
            0 => HyperBuds.Core.Accessory.ANC.AncLevel.Low,
            2 => HyperBuds.Core.Accessory.ANC.AncLevel.High,
            _ => HyperBuds.Core.Accessory.ANC.AncLevel.Medium,
        };

        /// <summary>
        /// 档位滑块是否可用：连接就绪且处于降噪模式时才放开。
        /// </summary>
        public bool IsAncLevelEnabled => (bool)GetValue(IsAncLevelEnabledProperty);

        /// <summary>
        /// 是否是 Redmi 品牌设备；绑定到标题前的品牌图标可见性。
        /// </summary>
        public bool IsRedmi
        {
            get => (bool)GetValue(IsRedmiProperty);
            set => SetValue(IsRedmiProperty, value);
        }

        /// <summary>
        /// 按「已就绪 + 处于降噪模式」重算档位滑块可用性。
        /// </summary>
        private void RefreshLevelEnabled()
        {
            SetValue(IsAncLevelEnabledPropertyKey, IsAncEnabled && AncMode == AncMode.Noise);
        }

        /// <summary>
        /// 建立 RCSP 会话并拉取一次设备数据（名称、电量、降噪模式）。
        /// 全过程在后台线程执行，结果切回 UI 线程显示，避免阻塞界面。
        /// </summary>
        /// <returns>连接成功返回 true。</returns>
        public async Task ConnectAsync()
        {
            if (string.IsNullOrWhiteSpace(_macAddress))
            {
                StatusText = "未指定设备地址";
                return;
            }

            // 连接过程中先锁住 ANC 操作区，避免用户在通道还没就绪时点降噪
            IsAncEnabled = false;
            StatusText = "正在连接…";

            try
            {
                // Connect/Authenticate 都是阻塞的 socket 调用，必须离开 UI 线程
                MobileAccessory? accessory = await Task.Run(() =>
                {
                    try
                    {
                        MobileAccessory opened = MobileAccessory.Connect(_macAddress);
                        opened.Authenticate();
                        return opened;
                    }
                    catch(Exception ex)
                    {
                        MessageBox.Show(ex.Message, "Hyper Buds",MessageBoxButton.OK);
                        return null;
                    }
                });

                if (accessory is null)
                    return;

                _accessory = accessory;
                StatusText = accessory.IsAuthenticated ? "已连接" : "已连接（未认证）";

                // 只有认证通过才放开 ANC：未认证通道上设备通常会直接丢弃控制命令
                IsAncEnabled = accessory.IsAuthenticated;
                RefreshLevelEnabled();

                // 主动查一次目标信息（CMD_GET_TARGET_INFO）拿名称与电量：0xFF 全位掩码表示请求全部属性
                DeviceAttr? info = await Task.Run<DeviceAttr?>(() =>
                {
                    accessory.SendCommand(RcspOpcode.GetTargetInfo, [0xFF, 0xFF, 0xFF, 0xFF], RcspApp.Auth);

                    RcspFrame? response = accessory.WaitResponse((byte)RcspOpcode.GetTargetInfo, 3000);
                    if (response == null || !response.Ok)
                    {
                        return null;
                    }

                    return DeviceAttr.Parse(response.Payload);
                });

                if (info != null && info.HasValue)
                {
                    if (!string.IsNullOrWhiteSpace(info.DeviceName))
                    {
                        // Redmi 系设备名自带品牌前缀，卡片上改用图标展示品牌，
                        // 所以只保留前缀之后的型号部分，避免和图片重复
                        if (info.DeviceName.StartsWith("Redmi", StringComparison.OrdinalIgnoreCase))
                        {
                            IsRedmi = true;
                            Title = info.DeviceName.Substring(5).TrimStart();
                        }
                        else
                        {
                            Title = info.DeviceName;
                        }
                    }

                    ShowBattery(info.Battery);
                }

                // 查一次降噪配置，把当前模式同步到界面上；此赋值处在设备回执语境，
                // 不能触发下发，所以直接写依赖属性而不是走会下发命令的公共路径
                await Task.Run(() => accessory.QueryConfigs(
                    (ushort)QueryConfigType.NoiseMode,
                    (ushort)QueryConfigType.NoiseLevel));

                StartListening(accessory);
            }
            catch (Exception ex)
            {
                // 连接失败时收回操作权限，保证界面不会向不存在的通道发命令
                IsAncEnabled = false;
                RefreshLevelEnabled();
                StatusText = $"连接失败：{ex.Message}";
            }
        }

        /// <summary>
        /// 断开当前会话，停止后台监听并释放通道。
        /// </summary>
        public void Disconnect()
        {
            _listenCts?.Cancel();
            _listenCts?.Dispose();
            _listenCts = null;

            _accessory?.Dispose();
            _accessory = null;
            IsAncEnabled = false;
            RefreshLevelEnabled();
            StatusText = "已断开";
        }

        /// <summary>
        /// 标题区域鼠标左键抬起：通知上层切换页面。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">鼠标事件参数。</param>
        private void OnTitleMouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            TitleClicked?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// 启动后台监听循环，接收设备主动上报的状态与配置变更。
        /// </summary>
        /// <param name="accessory">已建立的会话。</param>
        private void StartListening(MobileAccessory accessory)
        {
            _listenCts = new CancellationTokenSource();
            CancellationToken token = _listenCts.Token;
            accessory.Disconnected += delegate
            {
                Dispatcher.Invoke(() => TitleClicked?.Invoke(this, EventArgs.Empty));
            };
            // Listen 是死循环阻塞调用，放到后台线程；异常在后台捕获后回主线程提示，
            // 否则未观察的任务异常会让整个进程崩溃
            _ = Task.Run(() =>
            {
                try
                {
                    accessory.FrameReceived += frame => HandleFrame(frame);
                    accessory.Listen();
                }
                catch (Exception ex)
                {

                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    Dispatcher.Invoke(() => StatusText = $"连接已断开：{ex.Message}");
                }
            }, token);
        }

        /// <summary>
        /// 处理设备主动上报的帧，只关心状态上报与配置变更。
        /// </summary>
        /// <param name="frame">收到的帧。回调在后台线程触发，更新界面必须切回 Dispatcher。</param>
        private void HandleFrame(RcspFrame frame)
        {
            switch ((RcspOpcode)frame.Opcode)
            {
                case RcspOpcode.ReportDeviceStatus:
                    {
                        DeviceStatus status = DeviceStatus.Parse(frame.Payload);
                        if (status.HasValue)
                        {
                            Dispatcher.Invoke(() => ShowBattery(status.Battery));
                        }
                    }
                    break;

                case RcspOpcode.GetDeviceConfig:
                case RcspOpcode.NotifyDeviceConfig:
                    {
                        DeviceConfig conf = DeviceConfig.DecodeConfigs(frame.Payload);
                        if (!conf.TryGetValue((ushort)QueryConfigType.NoiseLevel, out byte[]? modeValue)
                            || modeValue.Length == 0)
                        {
                            break;
                        }

                        AncMode mode = (AncMode)modeValue[0];
                        AncLevel level = (AncLevel)modeValue[1];

                        // 设备回执同步到界面时要绕过 OnAncModeChanged，否则会把刚收到的模式再下发一遍
                        Dispatcher.Invoke(() =>
                        {
                            _suppressAncDispatch = true;
                            try
                            {
                                SetValue(AncLevelProperty, level switch
                                {
                                    Core.Accessory.ANC.AncLevel.Low => 0,
                                    Core.Accessory.ANC.AncLevel.High => 2,
                                    _ => 1,
                                });
                                SetValue(AncModeProperty, mode);

                                SetValue(IsAncLevelEnabledPropertyKey,AncMode == AncMode.Noise);
                            }
                            finally
                            {
                                _suppressAncDispatch = false;
                            }
                        });
                    }
                    break;

                default:
                    break;
            }
        }

        /// <summary>
        /// 把一份电量结果显示到卡片上。
        /// </summary>
        /// <param name="reading">电量结果，未取到的分路显示为 --。</param>
        private void ShowBattery(BatteryReading reading)
        {
            string left = reading.LeftPercent >= 0 ? $"{reading.LeftPercent}%" : "--";
            string right = reading.RightPercent >= 0 ? $"{reading.RightPercent}%" : "--";
            string box = reading.BoxPercent >= 0 ? $"{reading.BoxPercent}%" : "--";

            BatteryText.Text = $"电量 {left} / {right} / {box}";
        }

        /// <summary>
        /// 用户切换降噪模式时下发命令。
        /// </summary>
        /// <param name="d">被改动的依赖对象。</param>
        /// <param name="e">属性变更参数。</param>
        private static void OnAncModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not EarControl control || control._accessory == null || control._suppressAncDispatch)
            {
                // 尚未连接时只记录选择，等连接完成后由设备回执同步真实状态
                return;
            }

            AncMode mode = (AncMode)e.NewValue;

            // 切换模式会改变档位滑块的可用性，必须同步刷新
            control.RefreshLevelEnabled();

            // 下发同样是阻塞 socket 调用，放到后台线程执行
            d.Dispatcher.Invoke(() =>
            {
                try
                {
                    // 档位与模式一起下发：SetAncLevel 缺省档位会把设备打回 Medium
                    control._accessory.Anc.SetAncLevel(mode, MapLevel(control.AncLevel));
                }
                catch (Exception ex)
                {
                    control.Dispatcher.Invoke(() => control.StatusText = $"下发降噪失败：{ex.Message}");
                }
            });
        }

        /// <summary>
        /// 用户拖动档位滑块时下发命令。
        /// </summary>
        /// <param name="d">被改动的依赖对象。</param>
        /// <param name="e">属性变更参数。</param>
        private static void OnAncLevelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not EarControl control || control._accessory == null || control._suppressAncDispatch)
            {
                // 未连接或正在同步设备回执时不下发，避免回执与命令互相触发
                return;
            }

            AncMode mode = control.AncMode;

            // 档位只在降噪模式下有意义，其它模式拖动滑块直接忽略
            if (mode != AncMode.Noise)
            {
                return;
            }

            // 滑块位置 0/1/2 需重映射为协议枚举后再下发
            AncLevel level = MapLevel((int)e.NewValue);

            d.Dispatcher.Invoke(() =>
            {
                try
                {
                    control._accessory.Anc.SetAncLevel(mode, level);
                }
                catch (Exception ex)
                {
                    control.Dispatcher.Invoke(() => control.StatusText = $"下发降噪档位失败：{ex.Message}");
                }
            });
        }

        protected override void OnInitialized(EventArgs e)
        {
            base.OnInitialized(e);

            Dispatcher.Invoke(() => ConnectAsync());

            this.Unloaded += delegate
            {
                Disconnect();
            };
        }

        private void RadioButton_Click(object sender, RoutedEventArgs e)
        {
            if (e.Source is RadioButton rb)
            {
                rb.IsChecked = true;
            }
        }
    }
}
