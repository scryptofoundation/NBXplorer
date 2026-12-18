using System;
using NBitcoin;
using NBitcoin.DataEncoders;
using NBitcoin.Protocol;

namespace NBXplorer.Scrypt
{
	/// <summary>
	/// Dingocoin (DINGO), Dingocoin Core v1.18.2.0 (commit f142e544): Dogecoin 1.14.9 code with its own parameters.
	/// Source lines are src/chainparams.cpp unless named. Research: scrypto-pay-server docs/research/m3/dingocoin.md.
	/// Mainnet and regtest share Dogecoin's genesis and its address prefixes; regtest is byte-identical to Dogecoin
	/// regtest, so only the node's version tells them apart there.
	/// </summary>
	public class Dingocoin : NetworkSetBase
	{
		public static Dingocoin Instance { get; } = new Dingocoin();
		public override string CryptoCode => "DINGO";
		private Dingocoin() { }

		/// <summary>PROTOCOL_VERSION (version.h:12). Nodes drop peers below 70141 (net_processing.cpp:1337-1347).</summary>
		public const uint ProtocolVersion = 70144;
		/// <summary>Mainnet block 1, where the chain leaves Dogecoin's genesis (chainparams.cpp:202).</summary>
		public static readonly uint256 MainnetBlock1 = uint256.Parse("594a42d8fe16382085dc982135df72cf8fcea12d34e6efd566e2f9e442e2136f");

		// Anything below 1 DINGO is dust (primitives/transaction.h:201-202); min relay fee 1 DINGO/kB (validation.h:59).
		// MaxTxFee: 10,000 DINGO per byte, 10 million times the relay floor; about 27 USD for a 226-byte payment at
		// 0.0000118 USD (2026-12-18). Kept low enough that the fee of a 1 MB transaction (1e18 sat) fits a long.
		public static ScryptConsensusFactory Factory { get; } = new ScryptConsensusFactory(
			supportWitness: false,
			dustThreshold: Money.Coins(1m),
			minRelayTxFee: new FeeRate(Money.Coins(1m), 1000),
			maxTxFee: new FeeRate(Money.Coins(10_000m), 1));

		// Dogecoin's genesis coinbase ("Nintondo", 88 COIN), used by all three networks with different headers.
		const string GenesisMerkleRoot = "696ad20e2dd4365c7459b4a4a5af743d5e92c6da3229e6532cd605f6533f2a5b";
		const string GenesisCoinbase = "0101000000010000000000000000000000000000000000000000000000000000000000000000ffffffff1004ffff001d0104084e696e746f6e646fffffffff010058850c020000004341040184710fa689ad5023690c80f3a49c8f13f8d45b8c857fbcbc8bc4a8e4d3eb4b10f4d4604fa08dce601aaf0f470216fe1b51850b4acf21b179c45070ac7b03a9ac00000000";
		static string Genesis(string timeBitsNonce) =>
			"01000000" + new string('0', 64) + GenesisMerkleRoot + timeBitsNonce + GenesisCoinbase;

		static Consensus CreateConsensus(int halving, string powLimit, int maturity, bool minDifficulty) => new Consensus()
		{
			SubsidyHalvingInterval = halving,
			// MAX_MONEY, the per-amount bound (amount.h:32-33). There is no supply cap.
			MaxSupply = Money.Coins(10_000_000_000m),
			MajorityEnforceBlockUpgrade = 1500,
			MajorityRejectBlockOutdated = 1900,
			MajorityWindow = 2000,
			PowLimit = new Target(new uint256(powLimit)),
			// Digishield retargets every block (L140); only spacing matters to the indexer.
			PowTargetTimespan = TimeSpan.FromSeconds(60),
			PowTargetSpacing = TimeSpan.FromSeconds(60),
			PowAllowMinDifficultyBlocks = minDifficulty,
			// From height 5,000 (L141); 30 before it. Regtest is 60 in every era (L440).
			CoinbaseMaturity = maturity,
			PowNoRetargeting = false,
			ConsensusFactory = Factory,
			LitecoinWorkCalculation = true,
			// IsWitnessEnabled() returns false unconditionally (validation.cpp:3054-3060).
			SupportSegwit = false
		};

		protected override NetworkBuilder CreateMainnet()
		{
			return new NetworkBuilder()
				.SetConsensus(CreateConsensus(100000, "00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", 240, false))
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 30 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 22 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 158 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x02, 0xFA, 0xCA, 0xFD })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x02, 0xFA, 0xC3, 0x98 })
				// No segwit: a prefix no real address uses, so Bitcoin's bc1 is never taken as Dingocoin (as upstream does for DOGE).
				.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32("dingo"))
				.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32("dingo"))
				.SetMagic(0xc1c1c1c1)
				.SetPort(33117)
				.SetRPCPort(34646)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("dingo-main")
				.AddAlias("dingo-mainnet")
				.AddAlias("dingocoin-mainnet")
				.AddAlias("dingocoin-main")
				.SetUriScheme("dingocoin")
				.AddDNSSeeds(new[]
				{
					new DNSSeedData("vps.dingocoin.com", "dnsseed.dingocoin.com"),
					new DNSSeedData("australiacash.org", "seed.australiacash.org"),
					new DNSSeedData("seed1.dingocoin.com", "seed1.dingocoin.com"),
					new DNSSeedData("seed2.dingocoin.com", "seed2.dingocoin.com"),
					new DNSSeedData("seed3.dingocoin.com", "seed3.dingocoin.com"),
					new DNSSeedData("seed4.dingocoin.com", "seed4.dingocoin.com"),
					new DNSSeedData("seed5.dingocoin.com", "seed5.dingocoin.com"),
					new DNSSeedData("elecx.kmsoftware.org", "elecx.kmsoftware.org")
				})
				.AddSeeds(new NetworkAddress[0])
				// time 1386325540, bits 0x1e0ffff0, nonce 99943 (L80)
				.SetGenesis(Genesis("24a6a152" + "f0ff0f1e" + "67860100"));
		}

		protected override NetworkBuilder CreateTestnet()
		{
			return new NetworkBuilder()
				.SetConsensus(CreateConsensus(100000, "00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", 240, false))
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 113 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 196 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 241 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32("tdingo"))
				.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32("tdingo"))
				.SetMagic(0xdad7b1dc)
				.SetPort(43119)
				.SetRPCPort(44556)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("dingo-test")
				.AddAlias("dingo-testnet")
				.AddAlias("dingocoin-test")
				.AddAlias("dingocoin-testnet")
				.SetUriScheme("dingocoin")
				.AddDNSSeeds(new[] { new DNSSeedData("tn-seed.dingocoin.com", "tn-seed.dingocoin.com") })
				.AddSeeds(new NetworkAddress[0])
				// genesis reset 2025-04-08: time 1744147451, bits 0x1e0ffff0, nonce 2178581 (L248)
				.SetGenesis(Genesis("fb93f567" + "f0ff0f1e" + "153e2100"));
		}

		protected override NetworkBuilder CreateRegtest()
		{
			return new NetworkBuilder()
				.SetConsensus(CreateConsensus(150, "7fffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", 60, true))
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 111 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 196 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 239 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32("tdingo"))
				.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32("tdingo"))
				.SetMagic(0xdab5bffa)
				.SetPort(18444)
				.SetRPCPort(18332)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("dingo-reg")
				.AddAlias("dingo-regtest")
				.AddAlias("dingocoin-regtest")
				.AddAlias("dingocoin-reg")
				.SetUriScheme("dingocoin")
				.AddDNSSeeds(new DNSSeedData[0])
				.AddSeeds(new NetworkAddress[0])
				// time 1296688602, bits 0x207fffff, nonce 2 (L392)
				.SetGenesis(Genesis("dae5494d" + "ffff7f20" + "02000000"));
		}

		protected override void PostInit()
		{
			RegisterDefaultCookiePath("Dingocoin");
		}
	}
}
