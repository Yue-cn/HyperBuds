using HyperBuds.Core.Bluetooth;
using iNKORE.UI.WPF.Modern.Controls;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace HyperBuds.App.View
{
    /// <summary>
    /// DevicesControl.xaml 的交互逻辑：枚举本机已配对的经典蓝牙设备并展示，
    /// 点击单个设备后触发 <see cref="DeviceSelected"/> 事件交给上层处理连接。
    /// </summary>
    public partial class DevicesControl : UserControl
    {
        /// <summary>
        /// 界面列表的数据源，刷新时整体替换内容，绑定无需重新设置 DataContext。
        /// </summary>
        public ObservableCollection<BluetoothDevice> Devices { get; } = [];

        /// <summary>
        /// 用户点击某个设备的「连接」按钮时触发，参数为被选中的设备。
        /// </summary>
        public event EventHandler<BluetoothDevice>? DeviceSelected;

        public DevicesControl()
        {
            InitializeComponent();

            // 用代码设置 DataContext，避免 XAML 设计器阶段就触发枚举
            DataContext = this;
        }

        /// <summary>
        /// 「刷新」按钮点击：重新枚举本机已配对的蓝牙设备。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void OnRefreshClick(object sender, RoutedEventArgs e) => _ = Reload();

        /// <summary>
        /// 单个设备的「连接」按钮点击：把选中的设备抛给上层。
        /// </summary>
        /// <param name="sender">事件源，其 DataContext 为对应的 <see cref="BluetoothDevice"/>。</param>
        /// <param name="e">事件参数。</param>
        private void OnConnectClick(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: BluetoothDevice device })
            {
                DeviceSelected?.Invoke(this, device);
            }
        }

        /// <summary>
        /// 枚举本机蓝牙设备并填充列表；无适配器或异常时用状态文本提示，不抛出。
        /// </summary>
        private async Task Reload()
        {
            Devices.Clear();
            progressRing.IsActive = true;
            await Task.Delay(500);

            try
            {
                // BluetoothRadio 持有原生句柄，用完必须释放，故用 using 包住整个枚举过程
                using BluetoothRadio radio = new();
                IReadOnlyList<BluetoothDevice> found = BluetoothDeviceFinder.Enumerate(radio);

                foreach (BluetoothDevice device in found)
                {
                    // 只列音频类设备：手机/键盘等非音频设备无法建立 RCSP 会话
                    if (!device.IsAudioDevice)
                    {
                        continue;
                    }

                    Devices.Add(device);
                }

                StatusText.Text = Devices.Count > 0
                    ? $"适配器 {radio.Name}，发现 {Devices.Count} 个已配对音频设备"
                    : "未发现已配对的音频设备";
            }
            catch (InvalidOperationException ex)
            {
                // 无蓝牙适配器时构造函数抛 InvalidOperationException，属于可预期情况
                StatusText.Text = $"未检测到可用蓝牙适配器：{ex.Message}";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"枚举设备失败：{ex.Message}";
            }
            finally
            {
                progressRing.IsActive = false;
            }
        }

        /// <summary>
        /// 首次加载时自动枚举一次，省去用户手动点刷新。
        /// </summary>
        /// <param name="e">路由事件参数。</param>
        protected override void OnInitialized(EventArgs e)
        {
            base.OnInitialized(e);
            _ = Reload();
        }
    }
}
