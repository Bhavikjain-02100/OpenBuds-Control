using System;
using System.Collections.Generic;
using System.Text;

namespace RealmeBudsPortable
{
    public sealed class OpoMessage
    {
        public ushort Cmd;
        public byte Seq;
        public byte[] Payload;
    }

    public sealed class CustomEqPreset
    {
        public byte Id;
        public string Name;
        public bool Selected;
        public sbyte MinGain = -6;
        public sbyte MaxGain = 6;
        public List<ushort> Freqs = new List<ushort>();
        public List<sbyte> Gains = new List<sbyte>();
    }

    public sealed class KeyBinding
    {
        public byte Dev;    // 1=Left, 2=Right, 4=Both
        public byte Button; // 1=Primary, 6=Call
        public byte Action; // 1=Single, 2=Double, 3=Triple, 4=Hold, 5=Slide, 6=LongHold
        public byte Func;   // 0x00..0x1F
    }

    public sealed class PairedPeerDevice
    {
        public byte[] Mac = new byte[6]; // written order
        public string Name;
        public bool Connected;
        public bool ThisDevice;

        public string MacString
        {
            get
            {
                return string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}",
                    Mac[0], Mac[1], Mac[2], Mac[3], Mac[4], Mac[5]);
            }
        }
    }

    public sealed class BatteryCell
    {
        public byte Part; // 1=Left, 2=Right, 3=Case
        public byte Level;
        public bool Charging;
    }

    public sealed class BudsState
    {
        public bool Connected;
        public bool Connecting;
        public string RfcommService = string.Empty;
        public string LastError = string.Empty;
        public string DeviceName = string.Empty;
        public string ProductId = string.Empty;
        public string ModelName = "OpenBuds (OPOv1)";
        public string Firmware = string.Empty;
        public ModelProfile Profile;
        public bool IsAir6Pro;
        public bool IsAir6;

        public int? BatteryLeft;
        public bool ChargingLeft;
        public int? BatteryRight;
        public bool ChargingRight;
        public int? BatteryCase;
        public bool ChargingCase;

        public byte? WearLeft;  // 2,3,7=InEar; 4=InCase; 0=CaseClosed; 1,5=Out
        public byte? WearRight;
        public byte? WearCase;

        public HashSet<ushort> SupportedCommands = new HashSet<ushort>();
        public bool CapsKnown;

        public string AncMode = "Unknown";
        public string SmartAncLevel = string.Empty;
        public uint HoldCycleMask = 0x0B; // Off(1) + Trans(2) + ANC(8)

        public Dictionary<byte, byte> Features = new Dictionary<byte, byte>();
        public byte? EqPresetId;
        public sbyte? BassLevel;
        public sbyte?[] BassBands = new sbyte?[3];
        public byte? SpatialType;
        public List<CustomEqPreset> CustomEqs = new List<CustomEqPreset>();
        public List<KeyBinding> KeyBindings = new List<KeyBinding>();
        public List<PairedPeerDevice> PairedDevices = new List<PairedPeerDevice>();
        public byte? FitLeft;
        public byte? FitRight;
        public string FitResultText = string.Empty;
        public byte? AlertVolume;
    }

    public sealed class FrameReassembler
    {
        private readonly List<byte> _buf = new List<byte>();
        private List<byte> _slices;

        public List<OpoMessage> Push(byte[] chunk, int count)
        {
            for (int i = 0; i < count; i++) _buf.Add(chunk[i]);
            var results = new List<OpoMessage>();

            while (true)
            {
                int start = _buf.IndexOf(0xAA);
                if (start < 0)
                {
                    _buf.Clear();
                    break;
                }
                if (start > 0) _buf.RemoveRange(0, start);

                int totalLen, lenBytes;
                if (!TryReadLeb128(_buf, 1, out totalLen, out lenBytes))
                {
                    if (_buf.Count >= 4)
                    {
                        _buf.RemoveAt(0);
                        continue;
                    }
                    break;
                }

                if (_buf.Count < 2 + lenBytes) break;

                byte slice = _buf[1 + lenBytes];
                bool sliced = slice >= 1 && slice <= 3;
                int minLen = sliced ? 4 : 7;
                if (totalLen < minLen || totalLen > 4096)
                {
                    _buf.RemoveAt(0);
                    continue;
                }

                int frameSize = 1 + lenBytes + totalLen;
                if (_buf.Count < frameSize) break;

                byte[] body = new byte[totalLen];
                _buf.CopyTo(1 + lenBytes, body, 0, totalLen);
                _buf.RemoveRange(0, frameSize);

                OpoMessage msg = HandleBody(body);
                if (msg != null) results.Add(msg);
            }

            return results;
        }

        private OpoMessage HandleBody(byte[] body)
        {
            byte slice = body[0];
            if (slice == 0 || slice == 8)
            {
                return ParseMessage(body, 2);
            }
            if (slice == 1 && body.Length >= 3)
            {
                _slices = new List<byte>();
                for (int i = 3; i < body.Length; i++) _slices.Add(body[i]);
                return null;
            }
            if ((slice == 2 || slice == 3) && body.Length >= 3)
            {
                if (_slices == null) return null;
                for (int i = 3; i < body.Length; i++) _slices.Add(body[i]);
                if (slice == 3)
                {
                    byte[] full = _slices.ToArray();
                    _slices = null;
                    return ParseMessage(full, 0);
                }
                return null;
            }
            return null;
        }

        private static OpoMessage ParseMessage(byte[] data, int offset)
        {
            if (data.Length - offset < 5) return null;
            ushort cmd = (ushort)(data[offset] | (data[offset + 1] << 8));
            byte seq = data[offset + 2];
            int payLen = data[offset + 3] | (data[offset + 4] << 8);
            int avail = data.Length - (offset + 5);
            int take = Math.Min(payLen, avail);
            byte[] payload = new byte[take];
            if (take > 0) Buffer.BlockCopy(data, offset + 5, payload, 0, take);
            return new OpoMessage { Cmd = cmd, Seq = seq, Payload = payload };
        }

        private static bool TryReadLeb128(List<byte> buf, int start, out int value, out int bytesRead)
        {
            value = 0;
            bytesRead = 0;
            for (int i = 0; i < 3; i++)
            {
                if (start + i >= buf.Count) return false;
                byte b = buf[start + i];
                value |= (b & 0x7F) << (7 * i);
                bytesRead++;
                if ((b & 0x80) == 0) return true;
            }
            return false;
        }
    }

    public static class OppoProtocol
    {
        public const ushort CMD_HANDSHAKE = 0x0100;
        public const ushort CMD_PRODUCT_ID = 0x0103;
        public const ushort CMD_FIRMWARE = 0x0105;
        public const ushort CMD_BATTERY = 0x0106;
        public const ushort CMD_GESTURES_GET = 0x0108;
        public const ushort CMD_WEARING = 0x0109;
        public const ushort CMD_ANC_GET = 0x010C;
        public const ushort CMD_STATUS_GET = 0x010D;
        public const ushort CMD_EQ_GET = 0x010F;
        public const ushort CMD_DEVICES_GET = 0x0112;
        public const ushort CMD_EQ_CUSTOM_GET = 0x0122;
        public const ushort CMD_BASS_GET = 0x0124;
        public const ushort CMD_SPATIAL_GET = 0x012A;
        public const ushort CMD_BASS_BANDS_GET = 0x012C;
        public const ushort CMD_BATCH = 0x012F;
        public const ushort CMD_ALERT_VOL_GET = 0x0130;

        public const ushort CMD_BROADCAST_CODES = 0x0200;
        public const ushort CMD_REGISTER_ONE = 0x0201;
        public const ushort CMD_EVT_PUSH = 0x0204;
        public const ushort CMD_REGISTER_NOTIFY = 0x0205;

        public const ushort CMD_FIND_BUDS = 0x0400;
        public const ushort CMD_GESTURES_SET = 0x0401;
        public const ushort CMD_SET_FEATURE = 0x0403;
        public const ushort CMD_SET_ANC = 0x0404;
        public const ushort CMD_FIT_TEST = 0x0405;
        public const ushort CMD_SET_EQ = 0x0406;
        public const ushort CMD_VOLUME_ENHANCER = 0x0407;
        public const ushort CMD_DEVICE_ACTION = 0x040B;
        public const ushort CMD_SAVE_CUSTOM_EQ = 0x0418;
        public const ushort CMD_SET_BASS = 0x041B;
        public const ushort CMD_SPATIAL_SOURCE = 0x041E;
        public const ushort CMD_SPATIAL_TYPE = 0x0422;
        public const ushort CMD_ALERT_VOL_SET = 0x0427;
        public const ushort CMD_MULTI_CONNECT = 0x0429;

        public const byte FEAT_WEAR = 0x04;
        public const byte FEAT_GAME_MODE = 0x06;
        public const byte FEAT_AUTO_ANSWER = 0x08;
        public const byte FEAT_VOICE_BOOST = 0x09;
        public const byte FEAT_HEARING = 0x0B;
        public const byte FEAT_PERSONAL_ANC = 0x0C;
        public const byte FEAT_DUAL = 0x11;
        public const byte FEAT_HIRES = 0x18;
        public const byte FEAT_WIND_NOISE = 0x1A;
        public const byte FEAT_SPATIAL = 0x1B;
        public const byte FEAT_BASS_WAVE = 0x1D;
        public const byte FEAT_FIND_PHONE = 0x26;
        public const byte FEAT_GAME_MODE_MAIN = 0x28;

        // Capability bits from QuickBuds core/src/msg.rs
        private static readonly ushort[][] CapBits = new ushort[][]
        {
            new ushort[] { 0x0105 }, // 0
            new ushort[] { 0x0106 }, // 1
            new ushort[] { 0x0107 }, // 2
            new ushort[] { 0x0108, 0x0401, 0x0416 }, // 3
            new ushort[] { 0x0109 }, // 4
            new ushort[] { 0x0400 }, // 5
            new ushort[] { 0x0402 }, // 6
            new ushort[] { 0x0403 }, // 7
            new ushort[] { 0x010C, 0x0404 }, // 8
            new ushort[] { 0x0405 }, // 9
            new ushort[] { 0x0406, 0x010F }, // 10
            new ushort[] { 0x0407 }, // 11
            new ushort[0], // 12
            new ushort[] { 0x0408 }, // 13
            new ushort[] { 0x0409 }, // 14
            new ushort[0], // 15
            new ushort[0], // 16
            new ushort[] { 0x0114 }, // 17
            new ushort[0], // 18
            new ushort[] { 0x040E, 0x040D, 0x0115, 0x0116 }, // 19
            new ushort[] { 0x040F }, // 20
            new ushort[] { 0x0410, 0x0119 }, // 21
            new ushort[] { 0x0205 }, // 22
            new ushort[] { 0x0F00 }, // 23
            new ushort[0], // 24
            new ushort[] { 0x0118, 0x0411 }, // 25
            new ushort[] { 0x011A, 0x0412 }, // 26
            new ushort[] { 0x011C, 0x0413 }, // 27
            new ushort[0], // 28
            new ushort[] { 0x0112, 0x040B }, // 29
            new ushort[] { 0x011E, 0x011F, 0x0415 }, // 30
            new ushort[] { 0x040D }, // 31
            new ushort[0], // 32
            new ushort[] { 0x0121, 0x0417 }, // 33
            new ushort[] { 0x0122, 0x0418 }, // 34
            new ushort[] { 0x0419 }, // 35
            new ushort[] { 0x011D, 0x0414 }, // 36
            new ushort[] { 0x0123, 0x041A }, // 37
            new ushort[] { 0x0124, 0x041B }, // 38
            new ushort[] { 0x0125, 0x041C, 0x0127, 0x041D, 0x041F }, // 39
            new ushort[] { 0x0421, 0x0023, 0x0024, 0x0022, 0x0126, 0x0129 }, // 40
            new ushort[0], // 41
            new ushort[0], // 42
            new ushort[] { 0x041E }, // 43
            new ushort[] { 0x0420 }, // 44
            new ushort[] { 0x001C }, // 45
            new ushort[0], // 46
            new ushort[] { 0x0422, 0x012A }, // 47
            new ushort[0], // 48
            new ushort[] { 0x0423, 0x012B }, // 49
            new ushort[0], // 50
            new ushort[] { 0x0424 }, // 51
            new ushort[0], // 52
            new ushort[0], // 53
            new ushort[] { 0x012C }, // 54
            new ushort[0], // 55
            new ushort[] { 0x012F }, // 56
            new ushort[] { 0x0427, 0x0130 }, // 57
            new ushort[] { 0x0131, 0x0428 }, // 58
            new ushort[] { 0x0429, 0x0132 }, // 59
        };

        private static readonly ushort[] AlwaysCmds = new ushort[]
        {
            0x0100, 0x0101, 0x0102, 0x0103, 0x0104, 0x0106, 0x010B, 0x010D
        };

        public static byte[] BuildPacket(ushort cmd, byte seq, byte[] payload)
        {
            int payLen = payload == null ? 0 : payload.Length;
            int total = 7 + payLen;
            var pkt = new List<byte>(total + 3);
            pkt.Add(0xAA);
            WriteLeb128(pkt, total);
            pkt.Add(0x00);
            pkt.Add(0x00);
            pkt.Add((byte)(cmd & 0xFF));
            pkt.Add((byte)(cmd >> 8));
            pkt.Add(seq);
            pkt.Add((byte)(payLen & 0xFF));
            pkt.Add((byte)(payLen >> 8));
            if (payLen > 0) pkt.AddRange(payload);
            return pkt.ToArray();
        }

        private static void WriteLeb128(List<byte> outBuf, int len)
        {
            do
            {
                byte b = (byte)(len & 0x7F);
                len >>= 7;
                if (len != 0) b |= 0x80;
                outBuf.Add(b);
            } while (len != 0);
        }

        public static string LookupModelName(string productIdHex, string fallbackName)
        {
            ModelProfile mp = ModelCatalog.Find(productIdHex, fallbackName);
            if (mp != null) return mp.Name;
            return string.IsNullOrWhiteSpace(fallbackName) ? "realme Buds (" + productIdHex + ")" : fallbackName;
        }

        public static string DefaultAncNameFromWire(uint raw)
        {
            if (raw == 0) return "Unknown";
            if ((raw & (1u << 0)) != 0) return "Off";
            if ((raw & (1u << 1)) != 0) return "Transparency";
            if ((raw & (1u << 5)) != 0) return "ANC-Smart";
            if ((raw & (1u << 3)) != 0) return "ANC-Deep";
            if ((raw & (1u << 4)) != 0) return "ANC-Medium";
            if ((raw & (1u << 2)) != 0) return "ANC-Light";
            return "Bit " + TrailingZeros(raw);
        }

        public static string AncNameFromWire(BudsState state, uint raw)
        {
            if (state != null && state.Profile != null && state.Profile.AncReportModes != null)
            {
                return state.Profile.GetReportMode(raw);
            }
            return DefaultAncNameFromWire(raw);
        }

        public static int AncBitForName(BudsState state, string modeName)
        {
            if (state != null && state.Profile != null)
            {
                byte? b = state.Profile.GetSetBit(modeName);
                if (b.HasValue) return b.Value;
                if (modeName.StartsWith("ANC-", StringComparison.Ordinal))
                {
                    byte? fallback = state.Profile.GetSetBit("ANC-Deep") ?? state.Profile.GetSetBit("ANC");
                    if (fallback.HasValue) return fallback.Value;
                }
            }
            switch (modeName)
            {
                case "Off": return 0;
                case "Transparency": return 1;
                case "ANC-Light": return 2;
                case "ANC-Deep": return 3;
                case "ANC-Medium": return 4;
                case "ANC-Smart": return 5;
                case "Adaptive": return 11;
                default: return 3;
            }
        }

        private static int TrailingZeros(uint v)
        {
            int c = 0;
            while (v != 0 && (v & 1) == 0) { v >>= 1; c++; }
            return c;
        }

        public static string WearText(byte? raw)
        {
            if (!raw.HasValue) return "—";
            switch (raw.Value)
            {
                case 2:
                case 3:
                case 7:
                    return "In Ear";
                case 4:
                    return "In Case";
                case 0:
                    return "Case Closed";
                case 1:
                case 5:
                    return "Out";
                default:
                    return "State " + raw.Value;
            }
        }

        public static string EqPresetName(byte id)
        {
            switch (id)
            {
                case 0: return "Balanced (Pure Raw)";
                case 1: return "Bass Boost (Deep Bass)";
                case 2: return "Clear Vocals";
                case 3: return "Clear Bass (Pure Bass)";
                default: return "Preset #" + id;
            }
        }

        public static string GestureActionName(byte fn)
        {
            switch (fn)
            {
                case 0x00: return "None";
                case 0x01: return "Play / Pause";
                case 0x03: return "Voice Assistant";
                case 0x04: return "Voice Assistant (realme)";
                case 0x05: return "Previous Track";
                case 0x06: return "Next Track";
                case 0x08: return "Noise Control Cycle";
                case 0x0B: return "Volume Up";
                case 0x0C: return "Volume Down";
                case 0x0D: return "Switch Connected Device";
                case 0x11: return "Game Mode (Low Latency)";
                default: return string.Format("Action 0x{0:X2}", fn);
            }
        }

        private static readonly byte[] DefaultStatusIds = new byte[]
        {
            0x05, 0x04, 0x0B, 0x11, 0x13, 0x18, 0x06, 0x1B, 0x1C, 0x27, 0x28, 0x1D,
            0x09, 0x17, 0x30, 0x31, 0x3A, 0x32, 0x35, 0x37, 0x38, 0x3B, 0x0C, 0x1A
        };

        public static byte[] BuildStatusQueryPayload(BudsState state)
        {
            var set = new SortedSet<byte>();
            if (state != null && state.Profile != null && state.Profile.StatusQuery != null && state.Profile.StatusQuery.Length > 0)
            {
                foreach (byte b in state.Profile.StatusQuery) set.Add(b);
                if (state.Profile.GameId > 0) set.Add(state.Profile.GameId);
                else { set.Add(0x06); set.Add(0x28); }
                if (state.Profile.WindMode) set.Add(0x1A);
                if (state.Profile.VoiceBoost) set.Add(0x09);
                if (state.Profile.PersonalAnc) set.Add(0x0C);
                if (state.Profile.BassBands == 3) set.Add(0x1D);
            }
            else
            {
                foreach (byte b in DefaultStatusIds) set.Add(b);
            }
            var payload = new List<byte>(set.Count + 1);
            payload.Add((byte)set.Count);
            payload.AddRange(set);
            return payload.ToArray();
        }

        public static byte[] BuildAncSetPayload(int bit)
        {
            int byteIndex = bit / 8;
            byte[] p = new byte[2 + byteIndex + 1];
            p[0] = 0x01;
            p[1] = 0x01;
            p[2 + byteIndex] = (byte)(1 << (bit % 8));
            return p;
        }

        public static byte[] BuildHoldCyclePayload(uint mask, byte holdKind)
        {
            if (mask > 0xFF)
            {
                return new byte[] { 0x02, holdKind, (byte)(mask & 0xFF), (byte)((mask >> 8) & 0xFF) };
            }
            return new byte[] { 0x02, holdKind, (byte)(mask & 0xFF) };
        }

        public static byte[] BuildGesturesSetPayload(List<KeyBinding> bindings)
        {
            var p = new List<byte>(1 + bindings.Count * 4);
            p.Add((byte)bindings.Count);
            foreach (var b in bindings)
            {
                p.Add(b.Dev);
                p.Add(b.Button);
                p.Add(b.Action);
                p.Add(b.Func);
            }
            return p.ToArray();
        }

        public static byte[] BuildCustomEqPayload(byte action, CustomEqPreset preset)
        {
            byte[] nameBytes = Encoding.UTF8.GetBytes(preset.Name ?? "Custom");
            var p = new List<byte>();
            p.Add(action);
            p.Add((byte)preset.MinGain);
            p.Add((byte)preset.MaxGain);
            p.Add(preset.Id);
            p.Add((byte)nameBytes.Length);
            p.AddRange(nameBytes);
            p.Add((byte)preset.Freqs.Count);
            for (int i = 0; i < preset.Freqs.Count; i++)
            {
                ushort f = preset.Freqs[i];
                p.Add((byte)(f & 0xFF));
                p.Add((byte)(f >> 8));
                p.Add((byte)preset.Gains[i]);
            }
            return p.ToArray();
        }

        public static List<OpoMessage> Unbatch(OpoMessage batchReply)
        {
            var outList = new List<OpoMessage>();
            byte[] p = batchReply.Payload;
            if (p.Length < 2 || p[0] != 0) return outList;
            int count = p[1];
            int idx = 2;
            for (int i = 0; i < count; i++)
            {
                if (idx + 4 > p.Length) break;
                ushort cmd = (ushort)(p[idx] | (p[idx + 1] << 8));
                int len = p[idx + 2] | (p[idx + 3] << 8);
                idx += 4;
                if (idx + len > p.Length) break;
                byte[] body = new byte[len];
                Buffer.BlockCopy(p, idx, body, 0, len);
                idx += len;
                outList.Add(new OpoMessage
                {
                    Cmd = (ushort)(cmd | 0x8000),
                    Seq = batchReply.Seq,
                    Payload = body
                });
            }
            return outList;
        }

        public static OpoMessage BuildAutoReply(OpoMessage msg)
        {
            if ((msg.Cmd & 0x8000) != 0) return null;
            byte[] replyPayload = null;

            switch (msg.Cmd)
            {
                case 0x0500:
                {
                    uint unix = (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    replyPayload = new byte[]
                    {
                        0x00,
                        (byte)(unix & 0xFF),
                        (byte)((unix >> 8) & 0xFF),
                        (byte)((unix >> 16) & 0xFF),
                        (byte)((unix >> 24) & 0xFF)
                    };
                    break;
                }
                case 0x050C:
                    replyPayload = new byte[] { 0x00, 0x01, 0x00 };
                    break;
                case 0x051C:
                    replyPayload = new byte[] { 0x00, 0x00, 0x00 };
                    break;
                case 0x051D:
                    replyPayload = new byte[] { 0x01 };
                    break;
                case CMD_EVT_PUSH:
                    if (msg.Payload.Length >= 1 && msg.Payload[0] == 0xF2)
                    {
                        replyPayload = new byte[] { 0x00, 0xF2 };
                    }
                    else if (msg.Payload.Length >= 1 && msg.Payload[0] == 0xF4)
                    {
                        string jsonStr = msg.Payload.Length > 1
                            ? Encoding.UTF8.GetString(msg.Payload, 1, msg.Payload.Length - 1)
                            : string.Empty;
                        string echo = ExtractJsonCmdEcho(jsonStr);
                        byte[] echoBytes = Encoding.UTF8.GetBytes(echo);
                        replyPayload = new byte[2 + echoBytes.Length];
                        replyPayload[0] = 0x00;
                        replyPayload[1] = 0xF4;
                        Buffer.BlockCopy(echoBytes, 0, replyPayload, 2, echoBytes.Length);
                    }
                    break;
                default:
                {
                    ushort hi = (ushort)(msg.Cmd & 0x7F00);
                    if (hi != 0x0100 && hi != 0x0200 && hi != 0x0300 && hi != 0x0400 && hi != 0x0500 && hi != 0x0F00)
                    {
                        replyPayload = new byte[] { 0x01 };
                    }
                    break;
                }
            }

            if (replyPayload == null) return null;
            return new OpoMessage
            {
                Cmd = (ushort)(msg.Cmd | 0x8000),
                Seq = msg.Seq,
                Payload = replyPayload
            };
        }

        private static string ExtractJsonCmdEcho(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return "{}";
            int idx = json.IndexOf("\"cmd\"", StringComparison.Ordinal);
            if (idx < 0) return "{}";
            int colon = json.IndexOf(':', idx + 5);
            if (colon < 0) return "{}";
            int q1 = json.IndexOf('"', colon + 1);
            if (q1 < 0) return "{}";
            int q2 = json.IndexOf('"', q1 + 1);
            if (q2 < 0) return "{}";
            string val = json.Substring(q1 + 1, q2 - q1 - 1);
            return "{\"cmd\":\"" + val + "\"}";
        }

        public static string ApplyMessage(BudsState state, OpoMessage msg)
        {
            byte[] p = msg.Payload;
            switch (msg.Cmd)
            {
                case 0x8100: // Capability bitmap
                {
                    if (p.Length < 2 || p[0] != 0) return "Bitmap error";
                    state.SupportedCommands.Clear();
                    foreach (ushort c in AlwaysCmds) state.SupportedCommands.Add(c);
                    for (int bit = 0; bit < CapBits.Length; bit++)
                    {
                        int byteIdx = 1 + (bit / 8);
                        if (byteIdx >= p.Length) break;
                        if (((p[byteIdx] >> (bit % 8)) & 1) == 1)
                        {
                            foreach (ushort c in CapBits[bit]) state.SupportedCommands.Add(c);
                        }
                    }
                    state.CapsKnown = true;
                    return "Capabilities (" + state.SupportedCommands.Count + " commands)";
                }

                case 0x8103: // Product ID
                {
                    if (p.Length < 4 || p[0] != 0) return null;
                    uint id = (uint)(p[1] | (p[2] << 8) | (p[3] << 16));
                    string hex = id.ToString("X6");
                    state.ProductId = hex;
                    state.Profile = ModelCatalog.Find(hex, state.DeviceName);
                    state.ModelName = LookupModelName(hex, state.DeviceName);
                    state.IsAir6 = hex == "063412";
                    state.IsAir6Pro = hex == "063012";
                    return "Product ID " + hex + " (" + state.ModelName + ")";
                }

                case 0x8105: // Firmware
                {
                    if (p.Length < 3 || p[0] != 0) return null;
                    string text = Encoding.UTF8.GetString(p, 2, p.Length - 2);
                    string[] parts = text.Split(',');
                    var vers = new List<string>();
                    for (int i = 0; i + 2 < parts.Length; i += 3)
                    {
                        if (parts[i + 1].Trim() == "2") vers.Add(parts[i + 2].Trim());
                    }
                    if (vers.Count > 0)
                    {
                        state.Firmware = string.Join(".", vers.ToArray());
                        return "Firmware " + state.Firmware;
                    }
                    return null;
                }

                case 0x8106: // Battery
                    if (p.Length < 2 || p[0] != 0) return null;
                    return ApplyBatteryPairs(state, p, 1);

                case 0x8109: // Wearing
                {
                    if (p.Length < 3) return null;
                    int off = (p[0] >= 1 && p[0] <= 3 && p.Length >= 1 + p[0] * 2) ? 0 : 1;
                    return ApplyWearPairs(state, p, off);
                }

                case 0x810C: // ANC query
                    if (p.Length < 2 || p[0] != 0) return null;
                    return ApplyAncData(state, p, 1, isPush: false);

                case 0x810D: // Status switches
                    if (p.Length < 2 || p[0] != 0) return null;
                    return ApplyFeaturePairs(state, p, 1);

                case 0x0503: // Feature push
                    return ApplyFeaturePairs(state, p, 0);

                case 0x810F: // Current EQ preset
                    if (p.Length < 2 || p[0] != 0) return null;
                    state.EqPresetId = p[1];
                    return "EQ Preset: " + EqPresetName(p[1]);

                case 0x0504: // EQ preset push
                    if (p.Length < 1) return null;
                    state.EqPresetId = p[0];
                    return "EQ Preset changed: " + EqPresetName(p[0]);

                case 0x8124: // Bass level
                    if (p.Length < 4 || p[0] != 0) return null;
                    state.BassLevel = (sbyte)p[3];
                    return "Bass Boost level: " + state.BassLevel;

                case 0x812C: // 3-band Dynamic Sound (realme Air7/T310/T500/Wireless5+)
                {
                    if (p.Length < 2 || p[0] != 0) return null;
                    int cnt = p[1];
                    for (int i = 0; i < cnt && 2 + i * 4 + 3 < p.Length; i++)
                    {
                        int off = 2 + i * 4;
                        byte band = p[off + 3];
                        sbyte lvl = (sbyte)p[off + 2];
                        if (band >= 1 && band <= 3) state.BassBands[band - 1] = lvl;
                    }
                    return "Dynamic Sound bands loaded (" + cnt + ")";
                }

                case 0x0508: // 3-band Bass push
                {
                    if (p.Length >= 4)
                    {
                        sbyte lvl = (sbyte)p[2];
                        byte band = p[3];
                        if (band >= 1 && band <= 3) state.BassBands[band - 1] = lvl;
                        return "Dynamic Sound band " + band + "=" + lvl;
                    }
                    return null;
                }

                case 0x812A: // Spatial audio type
                    if (p.Length >= 2 && p[0] == 0)
                    {
                        state.SpatialType = p[1];
                        return "Spatial Audio type: " + p[1];
                    }
                    return null;

                case 0x0510:
                    if (p.Length >= 1)
                    {
                        state.SpatialType = p[0];
                        return "Spatial Audio type: " + p[0];
                    }
                    return null;

                case 0x8122: // Custom EQ list
                    if (p.Length < 2 || p[0] != 0) return null;
                    return ApplyCustomEqList(state, p, 1);

                case 0x0506:
                    return ApplyCustomEqList(state, p, 0);

                case 0x8108: // Key bindings
                {
                    if (p.Length < 2 || p[0] != 0) return null;
                    int n = p[1];
                    if (n == 0 || p.Length < 2 + n * 4) return null;
                    state.KeyBindings.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        int o = 2 + i * 4;
                        state.KeyBindings.Add(new KeyBinding
                        {
                            Dev = p[o],
                            Button = p[o + 1],
                            Action = p[o + 2],
                            Func = p[o + 3]
                        });
                    }
                    return "Touch controls loaded (" + n + " entries)";
                }

                case 0x8112: // Paired devices
                    if (p.Length < 2 || p[0] != 0) return null;
                    return ApplyDeviceList(state, p, 1);

                case 0x8130:
                    if (p.Length >= 2 && p[0] == 0)
                    {
                        state.AlertVolume = p[1];
                        return "Alert volume: " + p[1];
                    }
                    return null;

                case 0x8200:
                    if (p.Length >= 2 && p[0] == 0) return "Notifications offered: " + p[1];
                    return null;

                case 0x8205:
                    return "Event notifications subscribed";

                case CMD_EVT_PUSH:
                    return ApplyPushEvent(state, p);

                default:
                    if ((msg.Cmd & 0xFF00) == 0x8400 && p.Length >= 1)
                    {
                        return string.Format("Write 0x{0:X4} ack status={1}", msg.Cmd & 0x7FFF, p[0]);
                    }
                    return null;
            }
        }

        private static string ApplyPushEvent(BudsState state, byte[] p)
        {
            if (p.Length < 1) return null;
            byte code = p[0];
            switch (code)
            {
                case 0x01: return ApplyBatteryPairs(state, p, 1);
                case 0x02: return ApplyWearPairs(state, p, 1);
                case 0x03: return ApplyAncData(state, p, 1, isPush: true);
                case 0x04: // Fit test
                {
                    state.FitLeft = null;
                    state.FitRight = null;
                    for (int i = 1; i + 1 < p.Length; i += 2)
                    {
                        if (p[i] == 1) state.FitLeft = p[i + 1];
                        else if (p[i] == 2) state.FitRight = p[i + 1];
                    }
                    state.FitResultText = string.Format("L: {0}, R: {1}",
                        DescribeFit(state.FitLeft), DescribeFit(state.FitRight));
                    return "Fit Test -> " + state.FitResultText;
                }
                case 0x05: // Game mode push
                {
                    int idx = (state.ProductId == "062410" || state.ProductId == "062810" ||
                               state.ProductId == "063010" || state.ProductId == "063410") ? 3 : 1;
                    if (p.Length > idx)
                    {
                        byte gid = (state.Profile != null && state.Profile.GameId > 0) ? state.Profile.GameId : FEAT_GAME_MODE;
                        state.Features[gid] = (byte)(p[idx] != 0 ? 1 : 0);
                        return "Game Mode: " + (p[idx] != 0 ? "ON" : "OFF");
                    }
                    return null;
                }
                case 0x06: // Dual devices push
                    return ApplyDeviceList(state, p, 1);
                default:
                    return string.Format("Push event 0x{0:X2}", code);
            }
        }

        private static string DescribeFit(byte? code)
        {
            if (!code.HasValue) return "N/A";
            switch (code.Value)
            {
                case 1: return "Good Seal";
                case 0: return "Adjust Position";
                case 6: return "Poor Seal";
                default: return "Error (" + code.Value + ")";
            }
        }

        private static string ApplyBatteryPairs(BudsState state, byte[] p, int offset)
        {
            if (offset >= p.Length) return null;
            int count = p[offset];
            if (offset + 1 + count * 2 > p.Length) return null;
            var sb = new StringBuilder("Battery ");
            for (int i = 0; i < count; i++)
            {
                byte part = p[offset + 1 + i * 2];
                byte raw = p[offset + 2 + i * 2];
                int level = raw & 0x7F;
                bool charging = (raw & 0x80) != 0;
                if (part == 1) { state.BatteryLeft = level; state.ChargingLeft = charging; sb.Append("L=" + level + "% "); }
                else if (part == 2) { state.BatteryRight = level; state.ChargingRight = charging; sb.Append("R=" + level + "% "); }
                else if (part == 3)
                {
                    if (level > 0 || !state.BatteryCase.HasValue)
                    {
                        state.BatteryCase = level;
                    }
                    state.ChargingCase = charging;
                    sb.Append("Case=" + level + "% ");
                }
            }
            return sb.ToString().Trim();
        }

        private static string ApplyWearPairs(BudsState state, byte[] p, int offset)
        {
            if (offset >= p.Length) return null;
            int count = p[offset];
            if (offset + 1 + count * 2 > p.Length) return null;
            for (int i = 0; i < count; i++)
            {
                byte part = p[offset + 1 + i * 2];
                byte val = (byte)(p[offset + 2 + i * 2] & 0x07);
                if (part == 1) state.WearLeft = val;
                else if (part == 2) state.WearRight = val;
                else if (part == 3) state.WearCase = val;
            }
            return string.Format("Wear L={0} R={1}", WearText(state.WearLeft), WearText(state.WearRight));
        }

        private static string ApplyAncData(BudsState state, byte[] p, int offset, bool isPush)
        {
            if (offset + 2 >= p.Length) return null;
            byte action = p[offset];
            byte kind = p[offset + 1];
            uint val = 0;
            int len = Math.Min(4, p.Length - (offset + 2));
            for (int i = 0; i < len; i++) val |= ((uint)p[offset + 2 + i]) << (8 * i);

            if (action == 1 && kind == 1)
            {
                state.AncMode = AncNameFromWire(state, val);
                return "ANC Mode: " + state.AncMode;
            }
            if (action == 2 && !isPush)
            {
                state.HoldCycleMask = val;
                return string.Format("Hold cycle mask: 0x{0:X2}", val);
            }
            if (action == 4 && kind == 1)
            {
                state.SmartAncLevel = AncNameFromWire(state, val);
                return "Smart ANC active level: " + state.SmartAncLevel;
            }
            return null;
        }

        private static string ApplyFeaturePairs(BudsState state, byte[] p, int offset)
        {
            if (offset >= p.Length) return null;
            int count = p[offset];
            if (offset + 1 + count * 2 > p.Length) return null;
            for (int i = 0; i < count; i++)
            {
                byte id = p[offset + 1 + i * 2];
                byte val = p[offset + 2 + i * 2];
                state.Features[id] = val;
            }
            return "Switches updated (" + count + ")";
        }

        private static string ApplyCustomEqList(BudsState state, byte[] p, int offset)
        {
            if (offset >= p.Length) return null;
            int count = p[offset];
            int idx = offset + 1;
            var list = new List<CustomEqPreset>();
            for (int i = 0; i < count; i++)
            {
                if (idx + 5 > p.Length) break;
                bool selected = p[idx] == 1;
                sbyte minG = (sbyte)p[idx + 1];
                sbyte maxG = (sbyte)p[idx + 2];
                byte id = p[idx + 3];
                int nameLen = p[idx + 4];
                idx += 5;
                if (idx + nameLen + 1 > p.Length) break;
                string name = Encoding.UTF8.GetString(p, idx, nameLen);
                idx += nameLen;
                int bands = p[idx++];
                if (idx + bands * 3 > p.Length) break;
                var preset = new CustomEqPreset
                {
                    Id = id,
                    Name = name,
                    Selected = selected,
                    MinGain = minG,
                    MaxGain = maxG
                };
                for (int b = 0; b < bands; b++)
                {
                    ushort freq = (ushort)(p[idx] | (p[idx + 1] << 8));
                    sbyte gain = (sbyte)p[idx + 2];
                    preset.Freqs.Add(freq);
                    preset.Gains.Add(gain);
                    idx += 3;
                }
                list.Add(preset);
            }
            state.CustomEqs = list;
            return "Custom EQ presets: " + list.Count;
        }

        private static string ApplyDeviceList(BudsState state, byte[] p, int offset)
        {
            if (offset >= p.Length) return null;
            int count = p[offset];
            int idx = offset + 1;
            var list = new List<PairedPeerDevice>();
            for (int i = 0; i < count; i++)
            {
                if (idx + 10 > p.Length) break;
                var dev = new PairedPeerDevice();
                for (int m = 0; m < 6; m++) dev.Mac[m] = p[idx + 5 - m];
                dev.Connected = p[idx + 7] == 2;
                dev.ThisDevice = (p[idx + 8] & 1) != 0;
                int nameLen = p[idx + 9];
                idx += 10;
                if (idx + nameLen > p.Length) break;
                dev.Name = Encoding.UTF8.GetString(p, idx, nameLen);
                idx += nameLen;
                list.Add(dev);
            }
            state.PairedDevices = list;
            return "Dual devices: " + list.Count;
        }
    }
}
