using System.Security.Cryptography;
using BossRush.Online;

namespace BossRushRelay;

internal sealed class LobbyRooms(int maxRooms)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Room> _rooms = new(StringComparer.OrdinalIgnoreCase);

    internal sealed class Room(string code, RelayPeer host, bool versus)
    {
        public string Code { get; } = code;
        public RelayPeer Host { get; } = host;
        public bool Versus { get; } = versus;
        public RelayPeer Guest { get; set; }
    }

    public Room Create(RelayPeer host, bool versus)
    {
        lock (_gate)
        {
            if (_rooms.Count >= maxRooms)
                return null;

            string code;
            do
            {
                code = RandomNumberGenerator.GetString(RelayProtocol.CodeAlphabet, RelayProtocol.CodeLength);
            } while (_rooms.ContainsKey(code));

            var room = new Room(code, host, versus);
            host.Control($"CODE {code}");
            _rooms.Add(code, room);
            return room;
        }
    }

    public (Room Room, string Error) Join(string code, RelayPeer guest, bool versus)
    {
        lock (_gate)
        {
            if (!_rooms.TryGetValue(code, out var room))
                return (null, "NOT_FOUND");
            if (room.Versus != versus)
                return (null, "WRONG_MODE");
            if (room.Guest != null)
                return (null, "FULL");

            room.Host.Control("READY");
            guest.Control("READY");
            room.Guest = guest;
            return (room, null);
        }
    }

    public void Forward(Room room, RelayPeer sender, string snapshot)
    {
        lock (_gate)
        {
            if (!_rooms.TryGetValue(room.Code, out var active) || active != room)
                return;

            var recipient = sender == room.Host ? room.Guest : room.Host;
            recipient?.Snapshot(snapshot);
        }
    }

    public bool IsWaiting(Room room)
    {
        lock (_gate)
            return room.Guest == null;
    }

    public void Leave(Room room, RelayPeer peer)
    {
        lock (_gate)
        {
            if (!_rooms.TryGetValue(room.Code, out var active) || active != room)
                return;

            _rooms.Remove(room.Code);
            var other = peer == room.Host ? room.Guest : room.Host;
            other?.Control("ERROR PEER_LEFT");
            other?.Complete();
        }
    }
}
