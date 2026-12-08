// Add server prints to a recording: each is a packet of its own holding one unguaranteed RemoteCall, as a server's
// bottomprint() sends it (remoteEval(client, "BP", msg, timeout)), so the client runs remoteBP(2048, msg, timeout) on
// playback. An unguaranteed event needs no sequence number and the packet acks no move, so nothing else changes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ArenaPrototype.MapCompatibility.Tribes.Wire
{
    public static class TribesRecordingPrints
    {
        // Prints after the last record are left out. Kind is the remote call: "BP", "CP" or "TP".
        public static byte[] Insert(byte[] bytes, IEnumerable<(uint Ms, string Kind, string Text, int Timeout)> prints)
        {
            var rec = TribesRecording.Parse(bytes);
            var queue = new Queue<(uint Ms, string Kind, string Text, int Timeout)>(prints.OrderBy(p => p.Ms));
            var o = new MemoryStream();
            var w = new BinaryWriter(o);
            w.Write(bytes, 0, rec.HeaderLength);
            foreach (var (offset, end) in rec.Records)
            {
                uint time = BitConverter.ToUInt32(bytes, offset);
                while (queue.Count > 0 && queue.Peek().Ms < time) Write(w, queue.Dequeue());
                w.Write(bytes, offset, end - offset);
            }
            w.Write(0xffffffffu);
            return o.ToArray();
        }

        static void Write(BinaryWriter w, (uint Ms, string Kind, string Text, int Timeout) p)
        {
            var b = new TribesBitWriter();
            b.Flag(false); b.Flag(false); // no rate updates
            b.Flag(true);                 // events
            b.Flag(true); b.Flag(false);  // one, unguaranteed
            b.Int(1032 - 1024, 7);        // RemoteCall
            b.Int(3, 5);
            foreach (string s in new[] { p.Kind, p.Text, p.Timeout.ToString() })
            {
                byte[] text = Encoding.Latin1.GetBytes(s);
                int n = Math.Min(text.Length, 255);
                b.Flag(false); b.Int(n, 8); // uncompressed
                for (int i = 0; i < n; i++) b.Int(text[i], 8);
            }
            b.Flag(false); // end events
            b.Flag(false); // no control
            b.Flag(false); // no ghosts
            byte[] data = b.ToArray();
            w.Write(p.Ms);
            w.Write((byte)0xff);
            w.Write((ushort)data.Length);
            w.Write(data);
        }
    }
}
