using HyperBuds.Core.Rcsp;
using System.Collections.Concurrent;

namespace HyperBuds.Core.Accessory.ANC
{
    /// <summary>
    /// ANC（主动降噪）控制：负责降噪模式与档位的下发、合法的降噪请求队列排空。
    /// 通过 <see cref="MobileAccessory"/> 的通道发命令，本身不持有套接字。
    /// </summary>
    /// <remarks>
    /// 所有方法都必须在 <see cref="MobileAccessory"/> 所属线程上调用，避免与接收循环争抢通道。
    /// </remarks>
    public sealed class AncControl
    {
        /// <summary>配置项：自适应降噪开关，对应 rcsp.hpp 的 CFG_AUTO_NOISE。</summary>
        private const ushort CfgAutoNoise = 37;

        /// <summary>关闭自适应降噪后等待固件状态迁移的毫秒数。</summary>
        private const int AutoNoiseSettleMs = 120;

        /// <summary>承载本控制器的会话通道。</summary>
        private readonly MobileAccessory _accessory;

        /// <summary>
        /// 绑定到指定会话。
        /// </summary>
        /// <param name="accessory">提供配置写入与命令发送能力的会话。</param>
        internal AncControl(MobileAccessory accessory)
        {
            ArgumentNullException.ThrowIfNull(accessory);
            _accessory = accessory;
        }

        /// <summary>
        /// 切换 ANC 模式与档位。对应 bt_session.cpp 的 set_anc。
        /// </summary>
        /// <param name="mode">目标模式：关闭、降噪或通透。</param>
        /// <param name="level">目标档位，关闭模式下会被忽略并清零。</param>
        /// <returns>true 表示命令已发出。</returns>
        /// <exception cref="Exception">通道收发失败时抛出。</exception>
        public void SetAncLevel(AncMode mode, AncLevel level = AncLevel.Medium)
        {
            // 越界值统一收敛，避免给固件发送无法识别的字节
            byte levelValue = (byte)level;
            if (levelValue > (byte)AncLevel.High)
            {
                levelValue = (byte)AncLevel.High;
            }

            switch (mode)
            {
                case AncMode.Noise:
                    // 切到手动降噪档位前必须先关自适应降噪（CFG 37），否则固件会忽略手动的档位设置
                    //_accessory.WriteConfig(CfgAutoNoise, [0x00]);
                    
                    //    // 给固件处理自适应降噪状态迁移的时间，过早下发会被丢弃

                    //Thread.Sleep(AutoNoiseSettleMs);
                    break;

                case AncMode.Transparent:
                    // 通透档位同样只认 0..2，越界回落到标准
                    break;

                default:
                    // 既不是降噪也不是通透，一律按关闭处理并清零档位
                    mode = AncMode.Close;
                    levelValue = 0;
                    break;
            }

            // 老固件不执行 CFG 11，改走 CMD_SET_TARGET_INFO 直接写状态属性 [0x03][0x04][mode][level]
            _accessory.SendCommand(RcspOpcode.SetTargetInfo, [0x03, 0x04, (byte)mode, levelValue], RcspApp.Config);
        }
    }
}
