namespace TicketDisplayPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Exiled.API.Features;
    using Exiled.API.Interfaces;
    using Respawning;
    using PlayerRoles;
    using MEC;
    using CommandSystem.Commands.RemoteAdmin.Broadcasts;

    public class Plugin : Plugin<Config>
    {
        public override string Name => "Ticket Display Plugin";
        public override string Author => "Wujek_Foliarz";
        public override Version Version => new Version(1, 0, 0);

        // faction -> last time it gained influence
        private readonly Dictionary<Faction, DateTime> activeFactions = new();
        private readonly Dictionary<Player, CoroutineHandle> playerLoops = new();

        private const float StaleAfterSeconds = 6f;   // how long a faction stays "active" after its last gain
        private const float StepDuration = 0.4f;      // time each faction's message stays on screen

        private void Clear()
        {
            activeFactions.Clear();
            foreach (var handle in playerLoops.Values)
                Timing.KillCoroutines(handle);
            playerLoops.Clear();
        }

        public override void OnEnabled()
        {
            FactionInfluenceManager.InfluenceModified += OnInfluenceModified;
            Exiled.Events.Handlers.Server.RestartingRound += OnRestartingRound;
        }

        public override void OnDisabled()
        {
            FactionInfluenceManager.InfluenceModified -= OnInfluenceModified;
            Exiled.Events.Handlers.Server.RestartingRound -= OnRestartingRound;
            Clear();
        }

        private void OnRestartingRound()
        {
            Clear();
        }

        private void OnInfluenceModified(Faction faction, float newValue)
        {
            Log.Info("INFLUENCE CHANGED: " + faction + " -> " + newValue);

            activeFactions[faction] = DateTime.UtcNow;

            foreach (Player player in Player.List)
            {
                if (!playerLoops.TryGetValue(player, out CoroutineHandle handle) || !handle.IsRunning)
                {
                    playerLoops[player] = Timing.RunCoroutine(DisplayLoop(player));
                }
            }
        }

        private IEnumerator<float> DisplayLoop(Player player)
        {
            int step = 0;

            while (true)
            {
                // snapshot + prune stale factions
                var now = DateTime.UtcNow;
                var current = activeFactions
                    .Where(kv => (now - kv.Value).TotalSeconds <= StaleAfterSeconds)
                    .Select(kv => kv.Key)
                    .ToList();

                if (current.Count == 0)
                    yield break; // nothing active, stop the loop until next event restarts it

                foreach (Faction faction in current)
                {
                    if (!player.IsConnected)
                        yield break;

                    (string color, string who) = GetFactionInfo(faction);
                    
                    string arrow = "";

                    if (current.Count == 1)
                    {
                        arrow = step % 2 == 0 ? "" : "▲";
                    }
                    else
                    {
                        arrow = "▲";
                    }

                    string message =
                        "<align=right>"
                        + "<size=27>"
                        + $"<color={color}>{arrow}</color>"
                        + $" Wpływy <color={color}>{who}</color> wzrosły "
                        + $"<color={color}>{arrow}</color>"
                        + "</size>"
                        + "</align>";

                    player.ShowHint(message, StepDuration);
                    step++;

                    yield return Timing.WaitForSeconds(StepDuration);
                }
            }
        }

        private static (string color, string who) GetFactionInfo(Faction faction)
        {
            return faction switch
            {
                Faction.SCP => ("red", "Podmiotów SCP"),
                Faction.FoundationStaff => ("blue", "Fundacji"),
                Faction.FoundationEnemy => ("green", "Rebeliantów"),
                Faction.Flamingos => ("pink", "Flamingów"),
                _ => ("gray", "nikogo"),
            };
        }
    }

    public class Config : IConfig
    {
        public bool IsEnabled { get; set; } = true;
        public bool Debug { get; set; } = false;
    }
}