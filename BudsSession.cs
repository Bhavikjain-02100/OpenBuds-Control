using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace RealmeBudsPortable
{
    public sealed class BudsSession : IDisposable
    {
        private readonly object _stateLock = new object();
        private readonly BudsState _state = new BudsState();
        private readonly ConcurrentQueue<QueuedCommand> _txQueue = new ConcurrentQueue<QueuedCommand>();
        private Thread _worker;
        private volatile bool _stopRequested;
        private byte _seq = 1;

        public event Action StateChanged;
        public event Action<string> LogMessage;
        public event Action<string, bool> CommandFeedback;

        private sealed class QueuedCommand
        {
            public ushort Cmd;
            public byte[] Payload;
            public byte? FixedSeq;
            public int DelayAfterMs;
        }

        public BudsState Snapshot()
        {
            lock (_stateLock)
            {
                return new BudsState
                {
                    Connected = _state.Connected,
                    Connecting = _state.Connecting,
                    RfcommService = _state.RfcommService,
                    LastError = _state.LastError,
                    DeviceName = _state.DeviceName,
                    ProductId = _state.ProductId,
                    ModelName = _state.ModelName,
                    Firmware = _state.Firmware,
                    Profile = _state.Profile,
                    IsAir6 = _state.IsAir6,
                    IsAir6Pro = _state.IsAir6Pro,
                    BatteryLeft = _state.BatteryLeft,
                    ChargingLeft = _state.ChargingLeft,
                    BatteryRight = _state.BatteryRight,
                    ChargingRight = _state.ChargingRight,
                    BatteryCase = _state.BatteryCase,
                    ChargingCase = _state.ChargingCase,
                    WearLeft = _state.WearLeft,
                    WearRight = _state.WearRight,
                    WearCase = _state.WearCase,
                    SupportedCommands = new HashSet<ushort>(_state.SupportedCommands),
                    CapsKnown = _state.CapsKnown,
                    AncMode = _state.AncMode,
                    SmartAncLevel = _state.SmartAncLevel,
                    HoldCycleMask = _state.HoldCycleMask,
                    Features = new Dictionary<byte, byte>(_state.Features),
                    EqPresetId = _state.EqPresetId,
                    BassLevel = _state.BassLevel,
                    BassBands = (sbyte?[])_state.BassBands.Clone(),
                    SpatialType = _state.SpatialType,
                    CustomEqs = new List<CustomEqPreset>(_state.CustomEqs),
                    KeyBindings = new List<KeyBinding>(_state.KeyBindings),
                    PairedDevices = new List<PairedPeerDevice>(_state.PairedDevices),
                    FitLeft = _state.FitLeft,
                    FitRight = _state.FitRight,
                    FitResultText = _state.FitResultText,
                    AlertVolume = _state.AlertVolume
                };
            }
        }

        public void Connect(BtDeviceInfo device)
        {
            Disconnect();
            _stopRequested = false;
            QueuedCommand dummy;
            while (_txQueue.TryDequeue(out dummy)) { }

            lock (_stateLock)
            {
                _state.Connected = false;
                _state.Connecting = true;
                _state.RfcommService = string.Empty;
                _state.LastError = string.Empty;
                _state.DeviceName = device.Name;
                _state.Profile = ModelCatalog.Find(null, device.Name);
                _state.ModelName = _state.Profile != null ? _state.Profile.Name : (string.IsNullOrWhiteSpace(device.Name) ? "OpenBuds" : device.Name);
                _state.ProductId = string.Empty;
                _state.Firmware = string.Empty;
                _state.BassBands = new sbyte?[3];
                _state.SpatialType = null;
                _state.CapsKnown = false;
                _state.SupportedCommands.Clear();
                _state.Features.Clear();
                _state.KeyBindings.Clear();
                _state.PairedDevices.Clear();
                _state.CustomEqs.Clear();
                _state.BatteryLeft = null;
                _state.BatteryRight = null;
                _state.BatteryCase = null;
                _state.WearLeft = null;
                _state.WearRight = null;
                _state.WearCase = null;
                _state.AncMode = "Connecting...";
                _state.SmartAncLevel = string.Empty;
                _state.FitResultText = string.Empty;
            }
            RaiseStateChanged();

            _worker = new Thread(() => RunLoop(device))
            {
                IsBackground = true,
                Name = "BudsRfcommWorker"
            };
            _worker.Start();
        }

        public void Disconnect()
        {
            _stopRequested = true;
            if (_worker != null && _worker.IsAlive)
            {
                _worker.Join(1500);
            }
            _worker = null;
            lock (_stateLock)
            {
                _state.Connected = false;
                _state.Connecting = false;
                if (_state.AncMode == "Connecting...") _state.AncMode = "Disconnected";
            }
            RaiseStateChanged();
        }

        private void RaiseStateChanged()
        {
            var handler = StateChanged;
            if (handler != null) handler();
        }

        public void SendCommand(ushort cmd, byte[] payload, byte? fixedSeq = null, int delayAfterMs = 80)
        {
            _txQueue.Enqueue(new QueuedCommand
            {
                Cmd = cmd,
                Payload = payload ?? new byte[0],
                FixedSeq = fixedSeq,
                DelayAfterMs = delayAfterMs
            });
        }

        public void SetAncMode(string modeName)
        {
            BudsState snap = Snapshot();
            int bit = OppoProtocol.AncBitForName(snap, modeName);
            SendCommand(OppoProtocol.CMD_SET_ANC, OppoProtocol.BuildAncSetPayload(bit), delayAfterMs: 160);
            SendCommand(OppoProtocol.CMD_ANC_GET, new byte[] { 0x01, 0x01 }, delayAfterMs: 80);
            if (modeName == "ANC-Smart")
            {
                SendCommand(OppoProtocol.CMD_ANC_GET, new byte[] { 0x04, 0x01 }, delayAfterMs: 80);
            }
        }

        public void SetHoldCycleMask(uint mask)
        {
            BudsState snap = Snapshot();
            byte holdKind = (snap.Profile != null && snap.Profile.HoldType > 0) ? snap.Profile.HoldType : (byte)1;
            SendCommand(OppoProtocol.CMD_SET_ANC, OppoProtocol.BuildHoldCyclePayload(mask, holdKind), delayAfterMs: 160);
            SendCommand(OppoProtocol.CMD_ANC_GET, new byte[] { 0x02, holdKind }, delayAfterMs: 80);
        }

        public void SetSwitch(byte featureId, bool on)
        {
            SendCommand(OppoProtocol.CMD_SET_FEATURE, new byte[] { featureId, (byte)(on ? 1 : 0) }, delayAfterMs: 160);
            SendCommand(OppoProtocol.CMD_STATUS_GET, OppoProtocol.BuildStatusQueryPayload(Snapshot()), delayAfterMs: 80);
        }

        public void SetEqPreset(byte presetId)
        {
            SendCommand(OppoProtocol.CMD_SET_EQ, new byte[] { presetId }, delayAfterMs: 160);
            SendCommand(OppoProtocol.CMD_EQ_GET, new byte[0], delayAfterMs: 80);
        }

        public void SetBassLevel(sbyte level, byte band = 0)
        {
            byte[] p = band > 0
                ? new byte[] { 0xFB, 0x05, (byte)level, band }
                : new byte[] { 0xFB, 0x05, (byte)level };
            SendCommand(OppoProtocol.CMD_SET_BASS, p, delayAfterMs: 160);
            if (band > 0) SendCommand(OppoProtocol.CMD_BASS_BANDS_GET, new byte[0], delayAfterMs: 80);
            else SendCommand(OppoProtocol.CMD_BASS_GET, new byte[0], delayAfterMs: 80);
        }

        public void SetSpatialType(byte kind) // 0=off, 1=fixed, 2=head tracking
        {
            SendCommand(OppoProtocol.CMD_SPATIAL_TYPE, new byte[] { kind }, delayAfterMs: 160);
            SendCommand(OppoProtocol.CMD_SPATIAL_GET, new byte[0], delayAfterMs: 80);
        }

        public void SaveCustomEq(byte action, CustomEqPreset preset)
        {
            SendCommand(OppoProtocol.CMD_SAVE_CUSTOM_EQ, OppoProtocol.BuildCustomEqPayload(action, preset), delayAfterMs: 200);
            SendCommand(OppoProtocol.CMD_EQ_CUSTOM_GET, new byte[0], delayAfterMs: 80);
        }

        public void SetGestures(List<KeyBinding> bindings)
        {
            BudsState snap = Snapshot();
            byte[] gq = (snap.Profile != null && snap.Profile.GestureQuery != null) ? snap.Profile.GestureQuery : new byte[0];
            SendCommand(OppoProtocol.CMD_GESTURES_SET, OppoProtocol.BuildGesturesSetPayload(bindings), delayAfterMs: 200);
            SendCommand(OppoProtocol.CMD_GESTURES_GET, gq, delayAfterMs: 80);
        }

        public void SetFindBuds(bool ringing)
        {
            SendCommand(OppoProtocol.CMD_FIND_BUDS, new byte[] { (byte)(ringing ? 1 : 0) }, delayAfterMs: 80);
        }

        public void SetFitTest(bool start)
        {
            SendCommand(OppoProtocol.CMD_FIT_TEST, new byte[] { (byte)(start ? 1 : 0) }, delayAfterMs: 80);
        }

        public void SetVolumeEnhancer(bool on)
        {
            SendCommand(OppoProtocol.CMD_VOLUME_ENHANCER, new byte[] { (byte)(on ? 1 : 0) }, delayAfterMs: 80);
        }

        public void DeviceAction(byte[] mac, byte action) // 0=disconnect, 1=connect, 2=forget
        {
            BudsState snap = Snapshot();
            if (snap.Profile != null && snap.Profile.DualManage && !snap.Profile.DeviceAction &&
                (!snap.CapsKnown || snap.SupportedCommands.Contains(OppoProtocol.CMD_MULTI_CONNECT)))
            {
                // HeyMelody 0x0429: 1=connect, 2=disconnect, 3=forget, MAC in written order
                byte hmAct = action == 1 ? (byte)1 : (action == 0 ? (byte)2 : (byte)3);
                var p2 = new byte[7];
                p2[0] = hmAct;
                Buffer.BlockCopy(mac, 0, p2, 1, 6);
                SendCommand(OppoProtocol.CMD_MULTI_CONNECT, p2, delayAfterMs: 250);
            }
            else
            {
                var payload = new byte[8];
                payload[0] = 0x01;
                for (int i = 0; i < 6; i++) payload[1 + i] = mac[5 - i];
                payload[7] = action;
                SendCommand(OppoProtocol.CMD_DEVICE_ACTION, payload, delayAfterMs: 250);
            }
            SendCommand(OppoProtocol.CMD_DEVICES_GET, new byte[0], delayAfterMs: 80);
        }

        public void RefreshAll()
        {
            BudsState snap = Snapshot();
            if (!snap.Connected) return;
            EnqueueInitialReads(snap);
        }

        private void RunLoop(BtDeviceInfo device)
        {
            if (!device.Connected)
            {
                Log("NOTE", "Audio link not active; waking Bluetooth audio services...");
                BluetoothTransport.BringUpAudio(device.Address);
                Thread.Sleep(1100);
            }

            Log("NOTE", "Connecting RFCOMM to " + device.Name + " (" + device.AddressString + ")...");
            string svc = null, err = null;
            RfcommLink openedLink = null;
            int maxTries = device.Connected ? 1 : 2;
            for (int attempt = 0; attempt < maxTries && !_stopRequested; attempt++)
            {
                if (attempt > 0)
                {
                    Log("NOTE", "Retrying RFCOMM connection...");
                    Thread.Sleep(900);
                }
                openedLink = BluetoothTransport.ConnectOppo(device.Address, out svc, out err);
                if (openedLink != null) break;
            }

            using (RfcommLink link = openedLink)
            {
                if (link == null)
                {
                    string friendlyErr = err ?? "Failed to open RFCOMM socket";
                    Log("ERR", friendlyErr);
                    lock (_stateLock)
                    {
                        _state.Connected = false;
                        _state.Connecting = false;
                        _state.LastError = friendlyErr;
                        _state.AncMode = "Connect Failed";
                    }
                    RaiseStateChanged();
                    RaiseFeedback("Connection failed — make sure the case is open or earbuds are connected to PC", true);
                    return;
                }

                Log("NOTE", "RFCOMM connected via service UUID " + svc);
                lock (_stateLock)
                {
                    _state.Connected = true;
                    _state.Connecting = false;
                    _state.RfcommService = svc ?? string.Empty;
                    _state.LastError = string.Empty;
                    _state.AncMode = "Reading...";
                }
                RaiseStateChanged();
                RaiseFeedback("Connected to " + device.Name, false);

                var reassembler = new FrameReassembler();
                byte[] rxBuf = new byte[4096];

                // Handshake stage 1
                Thread.Sleep(250);
                SendRaw(link, OppoProtocol.CMD_HANDSHAKE, null, new byte[0]);
                PumpRead(link, reassembler, rxBuf, 200);
                SendRaw(link, OppoProtocol.CMD_PRODUCT_ID, null, new byte[0]);
                PumpRead(link, reassembler, rxBuf, 200);
                SendRaw(link, OppoProtocol.CMD_BROADCAST_CODES, null, new byte[0]);
                PumpRead(link, reassembler, rxBuf, 250);

                // Register notifications
                var notifyIds = new List<byte> { 0x01, 0x02, 0x03, 0x04 };
                BudsState snap = Snapshot();
                if (!snap.CapsKnown || snap.SupportedCommands.Contains(OppoProtocol.CMD_REGISTER_NOTIFY))
                {
                    var regPl = new List<byte> { (byte)notifyIds.Count };
                    regPl.AddRange(notifyIds);
                    SendRaw(link, OppoProtocol.CMD_REGISTER_NOTIFY, null, regPl.ToArray());
                }
                else
                {
                    foreach (byte id in notifyIds)
                    {
                        SendRaw(link, OppoProtocol.CMD_REGISTER_ONE, null, new byte[] { id });
                        PumpRead(link, reassembler, rxBuf, 80);
                    }
                }

                EnqueueInitialReads(Snapshot());

                DateTime lastPoll = DateTime.UtcNow;
                while (!_stopRequested && link.IsOpen)
                {
                    QueuedCommand q;
                    while (!_stopRequested && _txQueue.TryDequeue(out q))
                    {
                        if (!SendRaw(link, q.Cmd, q.FixedSeq, q.Payload))
                        {
                            _stopRequested = true;
                            break;
                        }
                        if (q.DelayAfterMs > 0) PumpRead(link, reassembler, rxBuf, q.DelayAfterMs);
                    }

                    if (_stopRequested) break;

                    string readErr;
                    int n = link.Read(rxBuf, out readErr);
                    if (n < 0)
                    {
                        Log("NOTE", readErr ?? "Link closed");
                        break;
                    }
                    if (n > 0)
                    {
                        ProcessIncomingBytes(link, reassembler, rxBuf, n);
                    }

                    if ((DateTime.UtcNow - lastPoll).TotalSeconds >= 45)
                    {
                        lastPoll = DateTime.UtcNow;
                        SendCommand(OppoProtocol.CMD_BATTERY, new byte[0], 0xF0, 60);
                        SendCommand(OppoProtocol.CMD_WEARING, new byte[0], 0xF2, 60);
                    }
                }
            }

            lock (_stateLock)
            {
                _state.Connected = false;
                _state.Connecting = false;
            }
            RaiseStateChanged();
        }

        private void RaiseFeedback(string msg, bool isError)
        {
            var fb = CommandFeedback;
            if (fb != null) fb(msg, isError);
        }

        private void EnqueueInitialReads(BudsState snap)
        {
            Func<ushort, bool> supports = cmd => !snap.CapsKnown || snap.SupportedCommands.Contains(cmd);
            byte holdKind = (snap.Profile != null && snap.Profile.HoldType > 0) ? snap.Profile.HoldType : (byte)1;
            byte[] gq = (snap.Profile != null && snap.Profile.GestureQuery != null) ? snap.Profile.GestureQuery : new byte[0];

            SendCommand(OppoProtocol.CMD_STATUS_GET, OppoProtocol.BuildStatusQueryPayload(snap), 0x00, 100);
            if (supports(OppoProtocol.CMD_ANC_GET))
            {
                SendCommand(OppoProtocol.CMD_ANC_GET, new byte[] { 0x01, 0x01 }, null, 90);
                SendCommand(OppoProtocol.CMD_ANC_GET, new byte[] { 0x04, 0x01 }, null, 90);
                SendCommand(OppoProtocol.CMD_ANC_GET, new byte[] { 0x02, holdKind }, null, 90);
            }
            SendCommand(OppoProtocol.CMD_BATTERY, new byte[0], 0xF0, 90);
            if (supports(OppoProtocol.CMD_WEARING)) SendCommand(OppoProtocol.CMD_WEARING, new byte[0], 0xF2, 90);
            if (supports(OppoProtocol.CMD_FIRMWARE)) SendCommand(OppoProtocol.CMD_FIRMWARE, new byte[0], null, 90);
            if (supports(OppoProtocol.CMD_GESTURES_GET)) SendCommand(OppoProtocol.CMD_GESTURES_GET, gq, null, 100);
            if (supports(OppoProtocol.CMD_EQ_GET)) SendCommand(OppoProtocol.CMD_EQ_GET, new byte[0], null, 90);
            if (supports(OppoProtocol.CMD_EQ_CUSTOM_GET)) SendCommand(OppoProtocol.CMD_EQ_CUSTOM_GET, new byte[0], null, 100);
            if (supports(OppoProtocol.CMD_BASS_GET)) SendCommand(OppoProtocol.CMD_BASS_GET, new byte[0], null, 90);
            if (supports(OppoProtocol.CMD_BASS_BANDS_GET)) SendCommand(OppoProtocol.CMD_BASS_BANDS_GET, new byte[0], null, 90);
            if (supports(OppoProtocol.CMD_SPATIAL_GET)) SendCommand(OppoProtocol.CMD_SPATIAL_GET, new byte[0], null, 90);
            if (supports(OppoProtocol.CMD_DEVICES_GET)) SendCommand(OppoProtocol.CMD_DEVICES_GET, new byte[0], null, 100);
            if (supports(OppoProtocol.CMD_ALERT_VOL_GET)) SendCommand(OppoProtocol.CMD_ALERT_VOL_GET, new byte[0], null, 80);
            if (supports(OppoProtocol.CMD_SPATIAL_SOURCE)) SendCommand(OppoProtocol.CMD_SPATIAL_SOURCE, new byte[] { 0x00 }, null, 80);
        }

        private void PumpRead(RfcommLink link, FrameReassembler reassembler, byte[] rxBuf, int durationMs)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(durationMs);
            while (!_stopRequested && DateTime.UtcNow < end)
            {
                string err;
                int n = link.Read(rxBuf, out err);
                if (n < 0)
                {
                    Log("NOTE", err ?? "Disconnected");
                    _stopRequested = true;
                    break;
                }
                if (n > 0) ProcessIncomingBytes(link, reassembler, rxBuf, n);
            }
        }

        private void ProcessIncomingBytes(RfcommLink link, FrameReassembler reassembler, byte[] buf, int count)
        {
            List<OpoMessage> msgs = reassembler.Push(buf, count);
            if (msgs.Count == 0) return;

            bool anyChanged = false;
            foreach (OpoMessage rawMsg in msgs)
            {
                List<OpoMessage> expanded = rawMsg.Cmd == 0x812F
                    ? OppoProtocol.Unbatch(rawMsg)
                    : new List<OpoMessage> { rawMsg };

                foreach (OpoMessage m in expanded)
                {
                    OpoMessage autoReply = OppoProtocol.BuildAutoReply(m);
                    if (autoReply != null)
                    {
                        SendRaw(link, autoReply.Cmd, autoReply.Seq, autoReply.Payload);
                    }

                    string summary;
                    lock (_stateLock)
                    {
                        summary = OppoProtocol.ApplyMessage(_state, m);
                    }
                    anyChanged = true;
                    if ((m.Cmd & 0xFF00) == 0x8400 && m.Payload.Length >= 1)
                    {
                        byte st = m.Payload[0];
                        if (st == 0) RaiseFeedback("Applied ✓", false);
                        else if (st == 14) RaiseFeedback("Place at least one earbud in your ear to change ANC", true);
                        else RaiseFeedback(string.Format("Device refused command (status {0})", st), true);
                    }
                    Log("RX", string.Format("cmd=0x{0:X4} seq=0x{1:X2} len={2}{3}",
                        m.Cmd, m.Seq, m.Payload.Length,
                        string.IsNullOrEmpty(summary) ? "" : " | " + summary));
                }
            }

            if (anyChanged) RaiseStateChanged();
        }

        private bool SendRaw(RfcommLink link, ushort cmd, byte? fixedSeq, byte[] payload)
        {
            byte seq;
            if (fixedSeq.HasValue)
            {
                seq = fixedSeq.Value;
            }
            else
            {
                _seq = (_seq >= 0xBF) ? (byte)1 : (byte)(_seq + 1);
                seq = _seq;
            }

            byte[] pkt = OppoProtocol.BuildPacket(cmd, seq, payload);
            string err;
            bool ok = link.Write(pkt, out err);
            Log(ok ? "TX" : "ERR", string.Format("cmd=0x{0:X4} seq=0x{1:X2} data={2}{3}",
                cmd, seq, ToHex(payload), ok ? "" : " | " + err));
            return ok;
        }

        private static string ToHex(byte[] data)
        {
            if (data == null || data.Length == 0) return "(empty)";
            var sb = new StringBuilder(data.Length * 3);
            int max = Math.Min(data.Length, 24);
            for (int i = 0; i < max; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(data[i].ToString("X2"));
            }
            if (data.Length > max) sb.Append(" ...");
            return sb.ToString();
        }

        private void Log(string dir, string text)
        {
            var lm = LogMessage;
            if (lm != null) lm(string.Format("[{0}] {1}: {2}", DateTime.Now.ToString("HH:mm:ss.fff"), dir, text));
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
