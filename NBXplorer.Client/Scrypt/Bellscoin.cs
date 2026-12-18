using System;
using NBitcoin;
using NBitcoin.DataEncoders;
using NBitcoin.Protocol;

namespace NBXplorer.Scrypt
{
	/// <summary>
	/// Bellscoin (BELLS), Bells Core v3.1.1-rc2 (BellsChain/bellscoin, commit 55a426dd): Bitcoin Core 28 with
	/// Namecoin-style AuxPoW, Scrypt proof of work and its own subsidy. Source lines are src/kernel/chainparams.cpp
	/// unless named. Research: scrypto-pay-server docs/research/m3/bellscoin.md.
	/// Mainnet is merge-mined from height 144,000 (chain ID 16, L137-138): its blocks carry an AuxPoW proof after the
	/// 80-byte header, read by <see cref="ScryptConsensusFactory"/>; the parent coinbase may carry witness data.
	/// Segwit from 144,000 (L125), taproot script rules on every block. Mainnet and testnet share the genesis block;
	/// regtest's magic and port are Bitcoin's (and Dogecoin's and Dingocoin's), so the node wiring keeps them apart.
	/// The unit is BEL, but BEL is Bella Protocol on exchanges: the code is BELLS.
	/// </summary>
	public class Bellscoin : NetworkSetBase
	{
		public static Bellscoin Instance { get; } = new Bellscoin();
		public override string CryptoCode => "BELLS";
		private Bellscoin() { }

		/// <summary>PROTOCOL_VERSION (node/protocol_version.h:12), Bitcoin Core 28's.</summary>
		public const uint ProtocolVersion = 70016;

		/// <summary>Mainnet block 1, read from our node; mainnet and testnet share the genesis.</summary>
		public static readonly uint256 MainnetBlock1 = uint256.Parse("75fc86c3debe0540d3ff064b8eb51abf845b6d3f9cfaecbdc822fa4807de28b3");

		// Bitcoin Core's policy: min relay 1,000 sat/kvB (policy/policy.h:57), dust at DUST_RELAY_TX_FEE 3,000 sat/kvB
		// (policy.h:55: 546 sat P2PKH, 294 P2WPKH). MaxTxFee: 1,000 sat per vbyte, 1,000 times the relay minimum;
		// 0.00141 BEL for a 141-vbyte P2WPKH payment.
		public static ScryptConsensusFactory Factory { get; } = new ScryptConsensusFactory(
			supportWitness: true,
			dustThreshold: Money.Zero,
			minRelayTxFee: new FeeRate(Money.Satoshis(1000), 1000),
			maxTxFee: new FeeRate(Money.Satoshis(1000), 1),
			dustRelayFee: new FeeRate(Money.Satoshis(3000), 1000));

		// The genesis blocks as our nodes serve them (getblock <hash> 0): CreateGenesisBlock(1383509530, 44481,
		// 0x1e0ffff0, 1, 88 BEL) on mainnet and testnet (L180, L293), (1383509530, 105, 0x200f0f0f) on regtest (L566),
		// the text "Nintondo" and Dogecoin's genesis key.
		const string GenesisCoinbase = "0101000000010000000000000000000000000000000000000000000000000000000000000000ffffffff1004ffff001d0104084e696e746f6e646fffffffff010058850c020000004341040184710fa689ad5023690c80f3a49c8f13f8d45b8c857fbcbc8bc4a8e4d3eb4b10f4d4604fa08dce601aaf0f470216fe1b51850b4acf21b179c45070ac7b03a9ac00000000";
		const string GenesisHeaderPrefix = "01000000" + "0000000000000000000000000000000000000000000000000000000000000000"
			+ "696ad20e2dd4365c7459b4a4a5af743d5e92c6da3229e6532cd605f6533f2a5b" + "1aae7652";
		const string MainGenesis = GenesisHeaderPrefix + "f0ff0f1e" + "c1ad0000" + GenesisCoinbase;
		const string RegtestGenesis = GenesisHeaderPrefix + "0f0f0f20" + "69000000" + GenesisCoinbase;

		static Consensus CreateConsensus(string powLimit, bool minDifficulty, bool noRetargeting) => new Consensus()
		{
			// nSubsidyHalvingInterval is "not used in Bells" (L116-117): 2 BEL a block forever after 518,399.
			SubsidyHalvingInterval = 100000,
			// MAX_MONEY, the per-amount bound (consensus/amount.h:26). There is no supply cap.
			MaxSupply = Money.Coins(92_000_000m),
			MajorityEnforceBlockUpgrade = 750,
			MajorityRejectBlockOutdated = 950,
			MajorityWindow = 1000,
			PowLimit = new Target(new uint256(powLimit)),
			// 4 hours, 60 s blocks on every network (L131-132, L255-256, L492-493); only spacing matters to the indexer.
			PowTargetTimespan = TimeSpan.FromHours(4),
			PowTargetSpacing = TimeSpan.FromSeconds(60),
			PowAllowMinDifficultyBlocks = minDifficulty,
			PowNoRetargeting = noRetargeting,
			// COINBASE_MATURITY (consensus/consensus.h), every network
			CoinbaseMaturity = 30,
			ConsensusFactory = Factory,
			LitecoinWorkCalculation = true,
			// By height: 144,000 on mainnet, 20 on testnet, 1 on regtest (L125, L249, L486). Taproot script rules are
			// in the base flags of every block (validation.cpp:2548).
			SupportSegwit = true,
			SupportTaproot = true
		};

		static NetworkBuilder Base(Consensus consensus, string hrp) => new NetworkBuilder()
			.SetConsensus(consensus)
			.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32(hrp))
			.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32(hrp))
			.SetBech32(Bech32Type.TAPROOT_ADDRESS, Encoders.Bech32(hrp))
			.SetMaxP2PVersion(ProtocolVersion)
			// bells: as in Bells Core's GUI (qt/guiutil.cpp:214); a dogecoin: URI is then not read as BELLS
			.SetUriScheme("bells")
			.AddSeeds(new NetworkAddress[0]);

		protected override NetworkBuilder CreateMainnet()
		{
			return Base(CreateConsensus("00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", false, false), "bel")
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 25 })
				// 30 is Dogecoin's and Dingocoin's P2PKH byte: a "D..." address parses here as a P2SH (research 8).
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 30 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 153 })
				// dgub / dgpv, Dogecoin's bytes (L196-197, drongo ExtendedKey.java:171-172)
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x02, 0xFA, 0xCA, 0xFD })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x02, 0xFA, 0xC3, 0x98 })
				// c0 c0 c0 c0 (L171-174), port L175
				.SetMagic(0xc0c0c0c0)
				.SetPort(19919)
				// chainparamsbase.cpp:43 (v4 moves it to 19918)
				.SetRPCPort(8332)
				.SetName("bells-main")
				.AddAlias("bells-mainnet")
				.AddAlias("bellscoin-mainnet")
				.AddAlias("bellscoin-main")
				.AddDNSSeeds(new[]
				{
					new DNSSeedData("bdnsseeder.quark.blue", "bdnsseeder.quark.blue"),
					new DNSSeedData("seed.letitring.lol", "seed.letitring.lol")
				})
				.SetGenesis(MainGenesis);
		}

		protected override NetworkBuilder CreateTestnet()
		{
			return Base(CreateConsensus("00ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", false, false), "tbel")
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 33 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 22 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 158 })
				// The node uses dgub/dgpv here too (L305-306); Sparrow-Scrypt and the server use tpub/tprv.
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				// c3 c3 c3 c3 (L284-287)
				.SetMagic(0xc3c3c3c3)
				.SetPort(29919)
				.SetRPCPort(18332)
				.SetName("bells-test")
				.AddAlias("bells-testnet")
				.AddAlias("bellscoin-test")
				.AddAlias("bellscoin-testnet")
				// DNS seeds cleared (L299); the fixed seeds are 65.21.242.142 and 135.181.105.55 on 29919.
				.AddDNSSeeds(new DNSSeedData[0])
				// the mainnet genesis (L293-296)
				.SetGenesis(MainGenesis);
		}

		protected override NetworkBuilder CreateRegtest()
		{
			return Base(CreateConsensus("0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f0f", true, true), "bcrt")
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 111 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 196 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 239 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				// fa bf b5 da (L522-525), Bitcoin's regtest magic
				.SetMagic(0xdab5bffa)
				.SetPort(18444)
				.SetRPCPort(18443)
				.SetName("bells-reg")
				.AddAlias("bells-regtest")
				.AddAlias("bellscoin-regtest")
				.AddAlias("bellscoin-reg")
				.AddDNSSeeds(new DNSSeedData[0])
				.SetGenesis(RegtestGenesis);
		}

		protected override void PostInit()
		{
			RegisterDefaultCookiePath("Bells", new FolderName() { TestnetFolder = "testnet3" });
		}
	}
}
