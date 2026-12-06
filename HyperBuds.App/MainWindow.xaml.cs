using System.ComponentModel;
using System.Windows;
using System.Windows.Media.Animation;

namespace HyperBuds.App
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            // 启动时先贴到屏幕右下角，作为滑入动画的起点
            // 用 WorkArea 而非 Screen 实际分辨率：它已扣除任务栏占用，无论任务栏在上下左右都成立
            Rect workArea = SystemParameters.WorkArea;

            Left = workArea.Right - Width - 8;
            Top = workArea.Bottom - Height - 8;
        }

        private void DevicesControl_DeviceSelected(object? sender, Core.Bluetooth.BluetoothDevice? e)
        {
            if (e is null)
                return;
            // 进入耳机卡片前先断开旧会话：同一时刻只维护一条 SPP 通道，避免两个控件抢同一设备
            DisconnectCurrentEar();

            View.EarControl earControl = new(e.MacAddress)
            {
                Title = string.IsNullOrWhiteSpace(e.Name) ? e.MacAddress : e.Name,
            };

            // 点卡片标题回到设备列表，由本窗口负责导航，控件只抛事件
            earControl.TitleClicked += (_, _) => ShowDevices();

            content.Child = earControl;
        }

        /// <summary>
        /// 切回设备列表页。
        /// </summary>
        private void ShowDevices()
        {
            DisconnectCurrentEar();
            content.Child = new View.DevicesControl
            {
                // 内容每次都是新实例，事件必须在这里重新挂上
            };

            ((View.DevicesControl)content.Child).DeviceSelected += DevicesControl_DeviceSelected;
        }

        /// <summary>
        /// 若当前承载的是耳机卡片，释放它的会话后再让控件被回收。
        /// </summary>
        private void DisconnectCurrentEar()
        {
            if (content.Child is View.EarControl ear)
            {
                ear.Disconnect();
            }
        }

        /// <summary>
        /// 托盘图标左键单击/双击：把窗口带回前台。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">路由事件参数。</param>
        private void TaskbarIcon_TrayLeftMouseUp(object sender, RoutedEventArgs e) => ShowWindow();

        /// <summary>
        /// 托盘右键菜单「显示窗口」。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">路由事件参数。</param>
        private void TaskbarIcon_ShowClick(object sender, RoutedEventArgs e) => ShowWindow();

        /// <summary>
        /// 托盘右键菜单「退出」：真正关闭窗口并结束进程。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">路由事件参数。</param>
        private void TaskbarIcon_ExitClick(object sender, RoutedEventArgs e)
        {
            DisconnectCurrentEar();

            TrayIcon?.Dispose();

            App.Current.Shutdown();
        }

        /// <summary>
        /// 把窗口从最小化或隐藏状态恢复到前台。
        /// </summary>
        private void ShowWindow()
        {
            Show();

            // 最小化状态下 WindowState 仍是 Minimized，需要显式还原，否则窗口只在任务栏闪一下
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }

            Activate();
            Topmost = true;
            Topmost = false;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            e.Cancel = true;

            this.Visibility = Visibility.Collapsed;

            base.OnClosing(e);
        }


    }
}
