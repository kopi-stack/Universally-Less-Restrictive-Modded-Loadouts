// Adapted from Echocean20/MoreLoadouts v1.6.0 (MIT). See Fitting/LICENSE.
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using Mirage;
using Mirage.Authentication;
using Mirage.Serialization;
using NuclearOption.Networking;
using NuclearOption.Networking.Authentication;
using UnityEngine;

namespace ULRML.Fit
{
    /// <summary>Server to a player who is joining. Players without this mod ignore it.</summary>
    public struct Hello
    {
        public int protocol;
        public string plan;
    }

    /// <summary>A joining player with this mod answering the server.</summary>
    public struct Answer
    {
        public int protocol;
        public string plan;
    }

    /// <summary>
    /// The server only accepts weapons that are on its own lists, so the added ones need everyone in a multiplayer game to
    /// have this mod. A server with it turns away players without it while they are joining, and tells them why.
    /// The server always speaks first: a server without the mod counts messages it doesn't know against the player
    /// who sent them, and would eventually kick them.
    /// </summary>
    public static class Multiplayer
    {
        public const int Protocol = 400;

        // The player isn't loading anything yet at this point, so an answer only takes as long as the connection does.
        private const float AnswerTime = 6f;

        private static readonly Dictionary<INetworkPlayer, Answer> Answers = new Dictionary<INetworkPlayer, Answer>();
        private static NetworkManagerNuclearOption network;
        private static string approved;
        internal static bool Matched(string plan) => joining && approved!=null && approved==plan;

        private static bool joining;



        public static void Attach(NetworkManagerNuclearOption manager)
        {
            if(!Plugin.Strict || network==manager)return;
            Writer<Hello>.Write = (writer, message) => {writer.WritePackedInt32(message.protocol);writer.WriteString(message.plan);};
            Reader<Hello>.Read = reader => new Hello { protocol = reader.ReadPackedInt32(), plan=reader.ReadString() };
            Writer<Answer>.Write = (writer, message) => {writer.WritePackedInt32(message.protocol);writer.WriteString(message.plan);};
            Reader<Answer>.Read = reader => new Answer { protocol = reader.ReadPackedInt32(), plan=reader.ReadString() };

            approved=null;joining=false;network = manager;
            manager.Server.Started.AddListener(() =>
            {
                Answers.Clear();
                manager.Server.MessageHandler.RegisterHandler<Answer>((player, answer) => Answers[player] = answer, true);
            });
            manager.Server.Disconnected.AddListener(player => Answers.Remove(player));
            manager.Client.Started.AddListener(() =>
            {
                approved = null;
                joining = !manager.Server.Active;

                manager.Client.MessageHandler.RegisterHandler<Hello>((server, hello) =>
                {
                    if(!joining || !Plugin.Strict)return;
                    var own=Plugin.CurrentPlan;
                    approved=Policy.Peer(hello.protocol,Protocol,own,hello.plan)?own:null;

                    server.Send(new Answer { protocol = Protocol,plan=own??"" });
                }, true);
            });
            manager.Client.Disconnected.AddListener(_ =>
            {
                approved=null;joining=false;

            });
        }

        /// <summary>Runs on the server once the game itself is happy to let a player in.</summary>
        public static async UniTask<AuthenticationResult> Check(UniTask<AuthenticationResult> game, INetworkPlayer player, CancellationToken cancel)
        {
            AuthenticationResult result = await game;
            if (!result.Success || player.IsHost || !Plugin.RequiresPeers)
                return result;

            string plan=Plugin.CurrentPlan;
            if(plan==null)return await Refuse(player,"ULRML is checking loadouts. Please retry after the server scan finishes.");
            Answers.Remove(player);
            player.Send(new Hello { protocol = Protocol,plan=plan });
            Answer answer;
            float giveUp = Time.unscaledTime + AnswerTime;
            while (!Answers.TryGetValue(player, out answer))
            {
                if (cancel.IsCancellationRequested || !player.IsConnected)
                    return AuthenticationResult.CreateFail("Left before the ULRML check finished");
                if (Time.unscaledTime > giveUp)
                    return await Refuse(player, "This server requires the ULRML mod.");
                await UniTask.Yield();
            }
            Answers.Remove(player);
            return plan==Plugin.CurrentPlan && Policy.Peer(answer.protocol,Protocol,plan,answer.plan)
                ? result
                : await Refuse(player, "ULRML plan mismatch. Finish scanning and check versions, packs and loadout settings.");
        }

        private static async UniTask<AuthenticationResult> Refuse(INetworkPlayer player, string reason)
        {
            // The game's own message for this, so it is shown properly whether or not the player has any mods.
            player.Send(new NetworkAuthenticatorNuclearOption.AuthFailReason { Reason = reason });
            await UniTask.Delay(500, ignoreTimeScale: true);
            return AuthenticationResult.CreateFail(reason);
        }
    }

    [HarmonyPatch(typeof(NetworkManagerNuclearOption), nameof(NetworkManagerNuclearOption.Awake))]
    internal static class NetworkAwakePatch
    {
        private static bool Prepare()=>Plugin.Strict;
        private static void Postfix(NetworkManagerNuclearOption __instance) => Multiplayer.Attach(__instance);
    }

    [HarmonyPatch(typeof(NetworkAuthenticatorNuclearOption), "AuthenticateAsync")]
    internal static class AuthenticatePatch
    {
        private static bool Prepare()=>Plugin.Strict;
        private static void Postfix(INetworkPlayer player, CancellationToken cancellationToken, ref UniTask<AuthenticationResult> __result) =>
            __result = Multiplayer.Check(__result, player, cancellationToken);
    }
}
