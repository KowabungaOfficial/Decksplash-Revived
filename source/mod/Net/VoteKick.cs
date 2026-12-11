// Decksplash Revived - vote to kick, decided by the host's server so nobody can fake or repeat votes:
// a player's vote is tied to their connection, one vote runs at a time, and cooldowns stop spamming.
// Pure .NET (no Unity).
using System;
using System.Collections.Generic;
using System.Linq;

namespace DeckSplashRevival.Net
{
    internal sealed class VoteKick
    {
        public const int State_None = 0, State_Active = 1, State_Passed = 2, State_Failed = 3, State_Denied = 4;
        public const int VoteSeconds = 30, StarterCooldown = 60, TargetCooldown = 90;

        readonly HostServer _server;
        bool _active;
        int _target, _starter;
        string _targetName = "";
        DateTime _ends;
        readonly Dictionary<int, bool> _votes = new Dictionary<int, bool>();
        readonly Dictionary<int, DateTime> _starterNext = new Dictionary<int, DateTime>(), _targetNext = new Dictionary<int, DateTime>();

        public VoteKick(HostServer server) { _server = server; }

        public void Reset() { _active = false; _votes.Clear(); _starterNext.Clear(); _targetNext.Clear(); }

        public void Request(int from, int[] req)
        {
            if (req == null || req.Length < 2) return;
            if (req[0] == 1) Start(from, req[1]);
            else if (req[0] == 2) Cast(from, req[1] != 0);
        }

        void Deny(int to, string why)
        {
            _server.SendTo(to, DsrEvents.VoteStatus, Status(State_Denied, why));
        }

        void Start(int from, int target)
        {
            List<HostServer.PlayerView> players = _server.Players();
            HostServer.PlayerView starter = players.FirstOrDefault(p => p.Nr == from), victim = players.FirstOrDefault(p => p.Nr == target);
            DateTime now = DateTime.UtcNow, next;
            if (starter == null) return;
            if (_active) { Deny(from, "A vote is already running."); return; }
            if (victim == null) { Deny(from, "That player isn't in the match any more."); return; }
            if (victim.Nr == from) { Deny(from, "You can't vote to kick yourself."); return; }
            if (victim.Host) { Deny(from, "The host can't be voted out."); return; }
            if (!starter.Host && (now - starter.Joined).TotalSeconds < _server.Settings.VoteMinSecondsInMatch) { Deny(from, "You've only just joined; wait a few seconds."); return; }
            if (_starterNext.TryGetValue(from, out next) && now < next) { Deny(from, "You can start another vote in " + Math.Ceiling((next - now).TotalSeconds) + " s."); return; }
            if (_targetNext.TryGetValue(target, out next) && now < next) { Deny(from, victim.Name + " was voted on recently; try again in " + Math.Ceiling((next - now).TotalSeconds) + " s."); return; }

            _active = true;
            _target = target;
            _targetName = victim.Name;
            _starter = from;
            _ends = now.AddSeconds(VoteSeconds);
            _votes.Clear();
            _votes[from] = true;
            _starterNext[from] = now.AddSeconds(StarterCooldown);
            HostServer.Info("Vote to kick " + victim.Name + " started by " + starter.Name);
            Evaluate();
        }

        void Cast(int from, bool yes)
        {
            if (!_active || from == _target || _votes.ContainsKey(from)) return;
            if (!_server.Players().Any(p => p.Nr == from)) return;
            _votes[from] = yes;
            Evaluate();
        }

        public void ActorsChanged()
        {
            if (!_active) return;
            if (!_server.Players().Any(p => p.Nr == _target))
            {
                _active = false;
                _server.Broadcast(DsrEvents.VoteStatus, Status(State_Failed, _targetName + " left the match."));
                return;
            }
            Evaluate();
        }

        public void Tick()
        {
            if (!_active) return;
            if (DateTime.UtcNow >= _ends)
            {
                _active = false;
                _targetNext[_target] = DateTime.UtcNow.AddSeconds(TargetCooldown);
                _server.Broadcast(DsrEvents.VoteStatus, Status(State_Failed, "Not enough votes to kick " + _targetName + "."));
                return;
            }
            // a once-a-second update keeps everyone's countdown right
            int left = SecondsLeft;
            if (left != _lastSent) { _lastSent = left; _server.Broadcast(DsrEvents.VoteStatus, Status(State_Active, null)); }
        }
        int _lastSent = -1;

        int SecondsLeft { get { return Math.Max(0, (int)Math.Ceiling((_ends - DateTime.UtcNow).TotalSeconds)); } }

        List<int> Eligible() { return _server.Players().Where(p => p.Nr != _target).Select(p => p.Nr).ToList(); }

        void Evaluate()
        {
            List<int> eligible = Eligible();
            int yes = _votes.Count(v => v.Value && eligible.Contains(v.Key)), no = _votes.Count(v => !v.Value && eligible.Contains(v.Key));
            int needed = eligible.Count / 2 + 1;
            if (yes >= needed)
            {
                _active = false;
                _server.Broadcast(DsrEvents.VoteStatus, Status(State_Passed, _targetName + " was voted out."));
                HostServer.Info(_targetName + " was voted out (" + yes + " of " + eligible.Count + ")");
                _server.Kick(_target, "You were voted out of the match by the other players.", "was voted out");
                return;
            }
            if (no > eligible.Count - needed)
            {
                _active = false;
                _targetNext[_target] = DateTime.UtcNow.AddSeconds(TargetCooldown);
                _server.Broadcast(DsrEvents.VoteStatus, Status(State_Failed, "The vote to kick " + _targetName + " failed."));
                return;
            }
            _lastSent = SecondsLeft;
            _server.Broadcast(DsrEvents.VoteStatus, Status(State_Active, null));
        }

        /// <summary>{ state, target, target name, starter, yes, no, needed, eligible, seconds left, voters[], message }</summary>
        object[] Status(int state, string message)
        {
            List<int> eligible = Eligible();
            int yes = _votes.Count(v => v.Value && eligible.Contains(v.Key)), no = _votes.Count(v => !v.Value && eligible.Contains(v.Key));
            return new object[]
            {
                state, _target, _targetName ?? "", _starter, yes, no, eligible.Count / 2 + 1, eligible.Count, SecondsLeft,
                _votes.Keys.ToArray(), message ?? ""
            };
        }
    }
}
