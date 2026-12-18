using System;
using NBitcoin;
using NBitcoin.DataEncoders;
using NBitcoin.Protocol;

namespace NBXplorer.Scrypt
{
	/// <summary>
	/// Luckycoin (LKY), Luckycoin Core v5.0.1 (commit 8b1fa2b5): Dogecoin 1.14.9 code with its own parameters and a
	/// chain id in every signature hash from height 276,500. Source lines are src/chainparams.cpp unless named.
	/// Research: scrypto-pay-server docs/research/m3/luckycoin.md.
	/// Mainnet magic equals Litecoin's and testnet magic equals Dogecoin testnet's, so the node wiring, not the
	/// handshake, keeps the chains apart.
	/// </summary>
	public class Luckycoin : NetworkSetBase
	{
		public static Luckycoin Instance { get; } = new Luckycoin();
		public override string CryptoCode => "LKY";
		private Luckycoin() { }

		/// <summary>PROTOCOL_VERSION (version.h:14), Dogecoin 1.14.9's.</summary>
		public const uint ProtocolVersion = 70015;

		/// <summary>
		/// From this height every legacy signature hash starts with <see cref="ChainId"/> (validation.cpp:611-617,
		/// the same height on every network).
		/// </summary>
		public const int ChainIdSignatureHeight = 276500;

		/// <summary>
		/// CHAIN_ID "LUCKYCOIN_REVIVAL" (script/interpreter.h:111), serialized as a uint256 the way the node hashes it.
		/// </summary>
		public static readonly uint256 ChainId = uint256.Parse("0000000000000000000000000000004c55434b59434f494e5f5245564956414c");

		// Soft dust 0.01 LKY (policy/policy.h:70; outputs below it pay 0.01 LKY extra fee each, luckycoin-fees.cpp:80);
		// min relay fee 0.001 LKY/kB (validation.h:59). MaxTxFee: 1 LKY per byte, 100,000 times the recommended
		// 0.01 LKY/kB; about 5 USD for a 226-byte payment at 0.0236 USD (2026-12-18).
		static ScryptConsensusFactory CreateFactory(bool chainIdSignatures) => new ScryptConsensusFactory(
			supportWitness: false,
			dustThreshold: Money.Coins(0.01m),
			minRelayTxFee: new FeeRate(Money.Coins(0.001m), 1000),
			maxTxFee: new FeeRate(Money.Coins(1m), 1),
			signatureHashPrefix: chainIdSignatures ? ChainId.ToBytes() : null);

		/// <summary>Mainnet is far past <see cref="ChainIdSignatureHeight"/>, so it always signs with the chain id.</summary>
		public static ScryptConsensusFactory MainnetFactory { get; } = CreateFactory(true);
		/// <summary>The private testnet and regtest chains stay below <see cref="ChainIdSignatureHeight"/>.</summary>
		public static ScryptConsensusFactory TestFactory { get; } = CreateFactory(false);

		// The genesis block (L52-57): Dogecoin's coinbase key, 88 LKY, the "Japan's Nikkei" text. Its own proof of work
		// is invalid and the node skips that check (luckycoin.cpp:107-111). All networks share it but for the nonce.
		const string GenesisPrefix = "01000000" + "0000000000000000000000000000000000000000000000000000000000000000"
			+ "f9abf8b1949a6a5c2362247fe78164d0041613381d3eab3e1e6e5638d0ef806f" + "10559c51" + "f0ff0f1e";
		const string GenesisCoinbase = "0101000000010000000000000000000000000000000000000000000000000000000000000000ffffffffda04ffff001d01044cd14d61792032322c20323031332c2031323a313620612e6d2e204544543a204a6170616e9273204e696b6b65692053746f636b2041766572616765204a503a4e494b202b312e3737252c20776869636820656e6465642061742074686569722068696768657374206c6576656c20696e206d6f7265207468616e206669766520796561727320696e2065616368206f6620746865206c6173742074687265652074726164696e672073657373696f6e732c20636c696d6265642061206675727468657220312e3225205765646e6573646179ffffffff010058850c020000004341040184710fa689ad5023690c80f3a49c8f13f8d45b8c857fbcbc8bc4a8e4d3eb4b10f4d4604fa08dce601aaf0f470216fe1b51850b4acf21b179c45070ac7b03a9ac00000000";
		static string Genesis(string nonce) => GenesisPrefix + nonce + GenesisCoinbase;

		static Consensus CreateConsensus(TimeSpan spacing, bool minDifficulty, ScryptConsensusFactory factory) => new Consensus()
		{
			SubsidyHalvingInterval = 100000,
			// MAX_MONEY, the per-amount bound (amount.h:32-33). There is no supply cap: the subsidy never reaches zero.
			MaxSupply = Money.Coins(20_000_000m),
			MajorityEnforceBlockUpgrade = 1500,
			MajorityRejectBlockOutdated = 1900,
			MajorityWindow = 2000,
			// ~uint256(0) >> 20 on every network, regtest included (L88, L240, L368)
			PowLimit = new Target(new uint256("00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff")),
			// 4 hours before digishield, 20 minutes after (L89, L130); only spacing matters to the indexer.
			PowTargetTimespan = TimeSpan.FromHours(4),
			PowTargetSpacing = spacing,
			PowAllowMinDifficultyBlocks = minDifficulty,
			// 70 on every network and era (L92, L131, L243, L281, L404)
			CoinbaseMaturity = 70,
			PowNoRetargeting = false,
			ConsensusFactory = factory,
			LitecoinWorkCalculation = true,
			// Segwit and CSV deployments have nTimeout 0 ("Disabled", L104-111): BIP9 fails them at once.
			SupportSegwit = false
		};

		protected override NetworkBuilder CreateMainnet()
		{
			return new NetworkBuilder()
				.SetConsensus(CreateConsensus(TimeSpan.FromSeconds(60), false, MainnetFactory))
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 47 })
				// Bitcoin's P2SH byte: a Luckycoin "3..." address is also a valid Bitcoin and Junkcoin address.
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 5 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 175 })
				// Bitcoin's xpub and xprv (L169-170)
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x88, 0xB2, 0x1E })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x88, 0xAD, 0xE4 })
				// No segwit: a prefix no real address uses, so Bitcoin's bc1 is never taken as Luckycoin.
				.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32("lky"))
				.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32("lky"))
				// fb c0 b6 db (L148-151), Litecoin mainnet's magic
				.SetMagic(0xdbb6c0fb)
				.SetPort(9917)
				.SetRPCPort(9918)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("lky-main")
				.AddAlias("lky-mainnet")
				.AddAlias("luckycoin-mainnet")
				.AddAlias("luckycoin-main")
				.SetUriScheme("luckycoin")
				.AddDNSSeeds(new[] { new DNSSeedData("mainnet.luckycoinfoundation.org", "mainnet.luckycoinfoundation.org") })
				.AddSeeds(new NetworkAddress[0])
				// nonce 11288888 (L155)
				.SetGenesis(Genesis("3841ac00"));
		}

		protected override NetworkBuilder CreateTestnet()
		{
			// No public testnet: its DNS seed does not resolve and it has no fixed seeds (research section 3).
			return new NetworkBuilder()
				.SetConsensus(CreateConsensus(TimeSpan.FromSeconds(60), true, TestFactory))
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 113 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 196 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 241 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32("tlky"))
				.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32("tlky"))
				// fc c1 b7 dc (L301-304), Dogecoin testnet's magic
				.SetMagic(0xdcb7c1fc)
				.SetPort(19917)
				.SetRPCPort(19918)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("lky-test")
				.AddAlias("lky-testnet")
				.AddAlias("luckycoin-test")
				.AddAlias("luckycoin-testnet")
				.SetUriScheme("luckycoin")
				.AddDNSSeeds(new DNSSeedData[0])
				.AddSeeds(new NetworkAddress[0])
				// nonce 12097647 (L308)
				.SetGenesis(Genesis("6f98b800"));
		}

		protected override NetworkBuilder CreateRegtest()
		{
			return new NetworkBuilder()
				// 20-minute spacing (L370)
				.SetConsensus(CreateConsensus(TimeSpan.FromMinutes(20), true, TestFactory))
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 113 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 196 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 241 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32("tlky"))
				.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32("tlky"))
				// fd c2 b8 dd (L421-424)
				.SetMagic(0xddb8c2fd)
				.SetPort(29917)
				.SetRPCPort(29918)
				.SetMaxP2PVersion(ProtocolVersion)
				.SetName("lky-reg")
				.AddAlias("lky-regtest")
				.AddAlias("luckycoin-regtest")
				.AddAlias("luckycoin-reg")
				.SetUriScheme("luckycoin")
				.AddDNSSeeds(new DNSSeedData[0])
				.AddSeeds(new NetworkAddress[0])
				// same genesis as testnet (L428)
				.SetGenesis(Genesis("6f98b800"));
		}

		protected override void PostInit()
		{
			RegisterDefaultCookiePath("Luckycoin");
		}
	}
}
