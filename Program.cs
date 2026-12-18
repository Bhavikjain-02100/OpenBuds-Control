using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;

namespace RealmeBudsPortable
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--self-test")
            {
                return RunSelfTest();
            }

            const string ShowEventName = "Local\\OpenBudsControl_ShowWindow";
            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\OpenBudsControl_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var showEv = EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            showEv.Set();
                        }
                    }
                    catch { }
                    return 0;
                }

                using (var showEv = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    var app = new Application();
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    var win = new MainWindow();
                    bool exiting = false;

                    var listener = new Thread(() =>
                    {
                        while (!exiting)
                        {
                            if (showEv.WaitOne(400) && !exiting)
                            {
                                try
                                {
                                    win.Dispatcher.BeginInvoke((Action)(() => win.BringToFront()));
                                }
                                catch { }
                            }
                        }
                    })
                    {
                        IsBackground = true,
                        Name = "SingleInstanceWakeListener"
                    };
                    listener.Start();

                    app.Run(win);
                    exiting = true;
                    showEv.Set();
                    listener.Join(600);
                }
            }
            return 0;
        }

        private static int RunSelfTest()
        {
            try
            {
                byte[] pkt = OppoProtocol.BuildPacket(0x0100, 1, new byte[0]);
                AssertBytes(pkt, new byte[] { 0xAA, 7, 0, 0, 0x00, 0x01, 1, 0, 0 }, "Handshake frame");

                byte[] ancPkt = OppoProtocol.BuildPacket(0x0404, 6, OppoProtocol.BuildAncSetPayload(3));
                AssertBytes(ancPkt, new byte[] { 0xAA, 10, 0, 0, 0x04, 0x04, 6, 3, 0, 1, 1, 8 }, "ANC Deep frame");

                var reasm = new FrameReassembler();
                var stream = new List<byte> { 0xAA, 0x80, 0x80, 0x80 };
                byte[] batReply = OppoProtocol.BuildPacket(0x8106, 0xF0, new byte[] { 0, 3, 1, 0x55, 2, 0xDA, 3, 0x3C });
                stream.AddRange(batReply);
                var msgs = reasm.Push(stream.ToArray(), stream.Count);
                if (msgs.Count != 1 || msgs[0].Cmd != 0x8106) throw new Exception("Failed to resync after bogus length");

                var state = new BudsState();
                OppoProtocol.ApplyMessage(state, msgs[0]);
                if (state.BatteryLeft != 0x55 || state.BatteryRight != (0xDA & 0x7F) || !state.ChargingRight || state.BatteryCase != 60)
                    throw new Exception("Battery decode mismatch");

                byte[] bigPayload = new byte[200];
                for (int i = 0; i < bigPayload.Length; i++) bigPayload[i] = (byte)i;
                byte[] inner = new byte[5 + bigPayload.Length];
                inner[0] = 0x15; inner[1] = 0x81; inner[2] = 4;
                inner[3] = (byte)(bigPayload.Length & 0xFF);
                inner[4] = (byte)(bigPayload.Length >> 8);
                Buffer.BlockCopy(bigPayload, 0, inner, 5, bigPayload.Length);

                var slicedStream = new List<byte>();
                int pos = 0, fsn = 0;
                while (pos < inner.Length)
                {
                    int chunk = Math.Min(80, inner.Length - pos);
                    byte sliceType = pos == 0 ? (byte)1 : (pos + chunk >= inner.Length ? (byte)3 : (byte)2);
                    slicedStream.Add(0xAA);
                    slicedStream.Add((byte)(3 + chunk));
                    slicedStream.Add(sliceType);
                    slicedStream.Add(0x00);
                    slicedStream.Add((byte)(fsn++));
                    for (int k = 0; k < chunk; k++) slicedStream.Add(inner[pos + k]);
                    pos += chunk;
                }
                var slicedMsgs = reasm.Push(slicedStream.ToArray(), slicedStream.Count);
                if (slicedMsgs.Count != 1 || slicedMsgs[0].Cmd != 0x8115 || slicedMsgs[0].Payload.Length != 200)
                    throw new Exception("Slice reassembly failed");

                OppoProtocol.ApplyMessage(state, new OpoMessage { Cmd = 0x8103, Seq = 2, Payload = new byte[] { 0, 0x12, 0x34, 0x06 } });
                if (state.ProductId != "063412" || !state.IsAir6 || state.ModelName != "realme Buds Air6")
                    throw new Exception("Product ID 063412 mismatch: " + state.ModelName);

                OppoProtocol.ApplyMessage(state, new OpoMessage { Cmd = 0x810C, Seq = 3, Payload = new byte[] { 0, 1, 1, 0x20 } });
                if (state.AncMode != "ANC-Smart") throw new Exception("ANC Smart decode failed: " + state.AncMode);

                // Multi-model compatibility checks (Air7 3-band bass, OnePlus Buds 4 ANC bit mapping, T100 seqless)
                var air7 = ModelCatalog.Find("064812", null);
                if (air7 == null || air7.BassBands != 3) throw new Exception("Air 7 model profile mismatch");
                var op4 = new BudsState { Profile = ModelCatalog.Find("065414", null), ProductId = "065414" };
                if (OppoProtocol.AncBitForName(op4, "ANC-Smart") != 7) throw new Exception("OnePlus Buds 4 ANC bit mismatch");
                OppoProtocol.ApplyMessage(state, new OpoMessage { Cmd = 0x812C, Seq = 4, Payload = new byte[] { 0, 3, 0xFB, 5, 2, 1, 0xFB, 5, 0, 2, 0xFB, 5, 0xFE, 3 } });
                if (state.BassBands[0] != 2 || state.BassBands[1] != 0 || state.BassBands[2] != -2)
                    throw new Exception("3-band Dynamic Sound decode failed");

                var timeReply = OppoProtocol.BuildAutoReply(new OpoMessage { Cmd = 0x0500, Seq = 0x14, Payload = new byte[4] });
                if (timeReply == null || timeReply.Cmd != 0x8500 || timeReply.Payload.Length != 5)
                    throw new Exception("Time auto-reply failed");

                byte[] jsonBytes = System.Text.Encoding.UTF8.GetBytes("{\"cmd\":\"a2dp_caton\"}");
                byte[] f4Payload = new byte[1 + jsonBytes.Length];
                f4Payload[0] = 0xF4;
                Buffer.BlockCopy(jsonBytes, 0, f4Payload, 1, jsonBytes.Length);
                var f4Reply = OppoProtocol.BuildAutoReply(new OpoMessage { Cmd = 0x0204, Seq = 0xFF, Payload = f4Payload });
                if (f4Reply == null || f4Reply.Cmd != 0x8204)
                    throw new Exception("F4 JSON auto-reply failed");

                var devs = BluetoothTransport.GetPairedDevices();
                Console.WriteLine("SELF-TEST PASSED! Paired Bluetooth devices visible: " + devs.Count);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("SELF-TEST FAILED: " + ex);
                return 1;
            }
        }

        private static void AssertBytes(byte[] actual, byte[] expected, string name)
        {
            if (actual.Length != expected.Length)
                throw new Exception(name + " length mismatch: got " + actual.Length + ", expected " + expected.Length);
            for (int i = 0; i < actual.Length; i++)
            {
                if (actual[i] != expected[i])
                    throw new Exception(string.Format("{0} byte[{1}] mismatch: got 0x{2:X2}, expected 0x{3:X2}", name, i, actual[i], expected[i]));
            }
        }
    }
}
