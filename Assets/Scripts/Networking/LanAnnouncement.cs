using System;
using System.IO;
using System.Linq;
using System.Text;
using Bumpolino.Controls;

namespace Bumpolino.Networking
{
    /// <summary>
    /// What PCs on the LAN say to each other before they are connected. A PC asks everybody whether there is a game, and
    /// each Host answers only the one who has asked. So only the Host needs to let anything through its firewall.
    /// </summary>
    static class LanAnnouncement
    {
        const int LongestName = 24;

        // The last character is the version. Others with a different one stay silent.
        static readonly byte[] QuestionMark = Encoding.ASCII.GetBytes("Bumpolino?2");
        static readonly byte[] AnswerMark = Encoding.ASCII.GetBytes("Bumpolino!2");

        public static byte[] Question => QuestionMark;

        public static bool IsQuestion(byte[] message) => message.SequenceEqual(QuestionMark);

        /// <param name="id">Tells games apart. A Host may be reached at several addresses.</param>
        public static byte[] Answer(int id, OpenGame game)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8);
            writer.Write(AnswerMark);
            writer.Write(id);
            writer.Write(game.Port);
            writer.Write((byte)game.Players);
            writer.Write(game.IsRaceRunning);
            writer.Write(game.Name);
            writer.Flush();
            return stream.ToArray();
        }

        /// <param name="address">Where it came from.</param>
        /// <returns>False if it is something else. Anybody on the LAN can send anything.</returns>
        public static bool TryRead(byte[] message, string address, out int id, out OpenGame game)
        {
            (id, game) = (0, default);
            if (!message.Take(AnswerMark.Length).SequenceEqual(AnswerMark)) return false;
            try
            {
                using var reader = new BinaryReader(new MemoryStream(message), Encoding.UTF8);
                reader.ReadBytes(AnswerMark.Length);
                id = reader.ReadInt32();
                var (port, players, isRaceRunning) = (reader.ReadUInt16(), reader.ReadByte(), reader.ReadBoolean());
                var name = new string(reader.ReadString().Where(letter => !char.IsControl(letter)).Take(LongestName).ToArray());
                game = new OpenGame(name, address, port, players, isRaceRunning);
                return true;
            }
            catch (Exception exception) when (exception is IOException or FormatException or ArgumentException)
            {
                return false;
            }
        }
    }
}
