using System;
using System.Collections.Generic;
using System.Text;

namespace HyperBuds.Core.Accessory.DeviceStatus
{
    public enum DeviceStatusType : byte
    {
        STATUS_ATTR_QUANTITY = 0x00,
        STATUS_ATTR_TWS = 0x01,
        STATUS_ATTR_ANC = 0x04,
    }
}
