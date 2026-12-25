using System;
using UnityEngine;

namespace VirtualCity.Demo
{
    /// <summary>
    /// How another game connects its own wallet, sound switches and save system. Copy this class
    /// into your game, fill in your own calls, and hand it over once before the city is opened:
    /// <code>City.Host = new ExampleHost(myWallet);</code>
    /// Whatever is not overridden keeps the simple built-in version, see CityHost.cs.
    /// </summary>
    public sealed class ExampleHost : CityHost
    {
        // Stands in for the wallet of your game.
        public sealed class Wallet
        {
            public int Coins = 250;
            public event Action Changed;
            public void Add(int amount, string reason) { Coins += amount; Debug.Log("+" + amount + " coins for " + reason); Changed?.Invoke(); }
        }
        readonly Wallet wallet;
        public ExampleHost(Wallet wallet) => this.wallet = wallet;

        public override int Coins => wallet.Coins;
        public override void AddCoins(int amount, string reason) => wallet.Add(amount, reason);

        // Your settings screen:
        public override bool EffectsOn => AudioListener.volume > 0;
        // public override bool VoiceOn { get => MySettings.Voice; set => MySettings.Voice = value; }

        // Your save system, for example one that also saves to a server:
        // public override int Load(string key, int otherwise) => MySave.Get(key, otherwise);
        // public override void Save(string key, int value) => MySave.Set(key, value);

        // The numbers above a conversation:
        // public override int Health => MyPlayer.Health;
        // public override int Reputation => MyPlayer.Reputation;
        // public override int Power => MyPlayer.Power;
    }
}
