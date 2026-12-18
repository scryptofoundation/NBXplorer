using System;
using System.Linq;
using System.Text;
using NBitcoin;
using NBitcoin.DataEncoders;
using NBitcoin.Protocol;

namespace NBXplorer.Scrypt
{
	/// <summary>
	/// Junkcoin (JKC), Junkcoin Core v4.0.3.1 (Junkcoin-Foundation/junkcoin, commit a05a082): Litecoin Core 0.21.4 with
	/// MWEB, plus Dogecoin's AuxPoW header. Source lines are src/chainparams.cpp unless named. Research:
	/// scrypto-pay-server docs/research/m3/junkcoin.md.
	/// Segwit, taproot and MWEB are active on mainnet (1,145,000, 1,155,000, 1,165,000). Over P2P a peer that does not
	/// ask for MWEB gets blocks and transactions without MWEB data, the way the indexer takes Litecoin's.
	/// Mainnet magic equals Litecoin's and Luckycoin's; testnet and regtest share one magic and one port, and mainnet
	/// and testnet share the genesis block.
	/// </summary>
	public class Junkcoin : NetworkSetBase
	{
		public static Junkcoin Instance { get; } = new Junkcoin();
		public override string CryptoCode => "JKC";
		private Junkcoin() { }

		/// <summary>PROTOCOL_VERSION (version.h), Litecoin 0.21's.</summary>
		public const uint ProtocolVersion = 70015;

		/// <summary>Mainnet block 1 (checkpoint, chainparams.cpp:205); mainnet and testnet share the genesis.</summary>
		public static readonly uint256 MainnetBlock1 = uint256.Parse("ca55073a54775a1ef78294f53f38a3e02d0654d7417f3cbbe4d28d17d50e07d0");
		/// <summary>Testnet block 1, from the public testnet's Esplora explorer (research section 2).</summary>
		public static readonly uint256 TestnetBlock1 = uint256.Parse("ccedee1fa436a1c599c1ad893c29a381aae7b273fe7c1e5a8c3d5e7e5e99915b");

		/// <summary>
		/// Nodes drop a peer whose user agent contains neither "JKC:3.1.1" nor "JunkcoinCore:4." (net_processing.cpp,
		/// "Peer version filtering"); this keeps the explorer's agent its own while passing that check.
		/// </summary>
		public const string UserAgentSuffix = " (JunkcoinCore:4.0 compatible)";

		// Bitcoin's fee-rate dust rule at DUST_RELAY_TX_FEE 30,000 sat/kB (policy/policy.h:52): 5,460 sat for P2PKH.
		// Min relay fee 1,000 sat/kB (validation.h:56). MaxTxFee: 10,000 sat per byte, 50 times the wallet's fallback
		// 200 sat/vB; 0.0226 JKC for a 226-byte payment.
		public static ScryptConsensusFactory Factory { get; } = new ScryptConsensusFactory(
			supportWitness: true,
			dustThreshold: Money.Zero,
			minRelayTxFee: new FeeRate(Money.Satoshis(1000), 1000),
			maxTxFee: new FeeRate(Money.Satoshis(10_000), 1),
			dustRelayFee: new FeeRate(Money.Satoshis(30_000), 1000));

		// CreateGenesisBlock (L31-67): Litecoin's construction with Junkcoin's text, Dogecoin's key, 50 JKC.
		const string GenesisText = "Wed May 1, 2013: Spot gold fell 1.3 percent to $1,457.90 an ounce by 3:11 p.m. EDT (1911 GMT)";
		const string GenesisKey = "040184710fa689ad5023690c80f3a49c8f13f8d45b8c857fbcbc8bc4a8e4d3eb4b10f4d4604fa08dce601aaf0f470216fe1b51850b4acf21b179c45070ac7b03a9";

		static string Genesis(uint time, uint nonce, uint bits)
		{
			var tx = Network.Main.CreateTransaction();
			tx.Version = 1;
			// 486604799 and CScriptNum(4) as the node pushes them (04 ffff001d, 01 04), then the text
			var text = Encoding.ASCII.GetBytes(GenesisText);
			var scriptSig = Encoders.Hex.DecodeData("04ffff001d0104").Concat(Op.GetPushOp(text).ToBytes()).ToArray();
			tx.Inputs.Add(new TxIn(new OutPoint(uint256.Zero, uint.MaxValue), Script.FromBytesUnsafe(scriptSig)));
			tx.Outputs.Add(Money.Coins(50m), new Script(Op.GetPushOp(Encoders.Hex.DecodeData(GenesisKey)), OpcodeType.OP_CHECKSIG));
			var block = Network.Main.Consensus.ConsensusFactory.CreateBlock();
			block.Header.Version = 1;
			block.Header.HashPrevBlock = uint256.Zero;
			block.Header.BlockTime = Utils.UnixTimeToDateTime(time);
			block.Header.Bits = new Target(bits);
			block.Header.Nonce = nonce;
			block.AddTransaction(tx);
			block.UpdateMerkleRoot();
			return Encoders.Hex.EncodeData(block.ToBytes());
		}

		static Consensus CreateConsensus(string powLimit, TimeSpan timespan, bool minDifficulty, bool noRetargeting,
			int maturity) => new Consensus()
		{
			SubsidyHalvingInterval = 100000,
			// MAX_MONEY, the per-amount bound (amount.h:25). The subsidy has a tail, so there is no supply cap.
			MaxSupply = Money.Coins(54_000_000m),
			// Litecoin 0.21 has no majority rule; NBitcoin.Altcoins Litecoin's values, unused by the indexer.
			MajorityEnforceBlockUpgrade = 750,
			MajorityRejectBlockOutdated = 950,
			MajorityWindow = 1000,
			PowLimit = new Target(new uint256(powLimit)),
			// Digishield retargets every block later on; only spacing matters to the indexer.
			PowTargetTimespan = timespan,
			PowTargetSpacing = TimeSpan.FromSeconds(60),
			PowAllowMinDifficultyBlocks = minDifficulty,
			PowNoRetargeting = noRetargeting,
			// Consensus maturity: 70 on mainnet (L145), 30 on testnet and regtest (L349, L514). The mempool and wallet
			// use 70 everywhere (consensus.h:22).
			CoinbaseMaturity = maturity,
			ConsensusFactory = Factory,
			LitecoinWorkCalculation = true,
			// By height, not BIP9: segwit and taproot from 1,145,000 and 1,155,000 on mainnet, 0 on regtest.
			SupportSegwit = true,
			SupportTaproot = true
		};

		static NetworkBuilder Base(Consensus consensus, string hrp) => new NetworkBuilder()
			.SetConsensus(consensus)
			.SetBech32(Bech32Type.WITNESS_PUBKEY_ADDRESS, Encoders.Bech32(hrp))
			.SetBech32(Bech32Type.WITNESS_SCRIPT_ADDRESS, Encoders.Bech32(hrp))
			.SetBech32(Bech32Type.TAPROOT_ADDRESS, Encoders.Bech32(hrp))
			.SetMaxP2PVersion(ProtocolVersion)
			.SetUriScheme("junkcoin")
			.AddSeeds(new NetworkAddress[0]);

		protected override NetworkBuilder CreateMainnet()
		{
			return Base(CreateConsensus("00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", TimeSpan.FromDays(1), false, false, 70), "jc")
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 16 })
				// Bitcoin's P2SH byte: a Junkcoin "3..." address is also a valid Bitcoin and Luckycoin address.
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 5 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 144 })
				// Bitcoin's xpub and xprv (L188-189)
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x88, 0xB2, 0x1E })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x88, 0xAD, 0xE4 })
				// fb c0 b6 db (L164-167), Litecoin mainnet's magic
				.SetMagic(0xdbb6c0fb)
				// P2P and RPC both default to 9771 (L168, chainparamsbase.cpp:47), so a working node sets one of them;
				// the Scrypto node bundle keeps P2P on 9771 and moves RPC to 9772.
				.SetPort(9771)
				.SetRPCPort(9772)
				.SetName("jkc-main")
				.AddAlias("jkc-mainnet")
				.AddAlias("junkcoin-mainnet")
				.AddAlias("junkcoin-main")
				.AddDNSSeeds(new[]
				{
					new DNSSeedData("mainnet.junk-coin.com", "mainnet.junk-coin.com"),
					new DNSSeedData("junk-seed.s3na.xyz", "junk-seed.s3na.xyz"),
					new DNSSeedData("jkc-seed.junkiewally.xyz", "jkc-seed.junkiewally.xyz")
				})
				// time 1367394064, nonce 112158625, bits 0x1e0ffff0 (L173)
				.SetGenesis(Genesis(1367394064, 112158625, 0x1e0ffff0));
		}

		protected override NetworkBuilder CreateTestnet()
		{
			return Base(CreateConsensus("00000fffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", TimeSpan.FromHours(4), true, false, 30), "tjc")
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 111 })
				// the same byte as mainnet (L373): a testnet P2SH string equals a mainnet one
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 5 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 239 })
				// The node uses Dogecoin's dgub/dgpv here (L376-377); Sparrow-Scrypt and the server use tpub/tprv.
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				// fc c1 b7 dc (L352-355), Dogecoin testnet's and Luckycoin testnet's
				.SetMagic(0xdcb7c1fc)
				.SetPort(19771)
				.SetRPCPort(19771)
				.SetName("jkc-test")
				.AddAlias("jkc-testnet")
				.AddAlias("junkcoin-test")
				.AddAlias("junkcoin-testnet")
				// The DNS seeds give Cloudflare addresses or nothing (research section 3): nodes need -addnode.
				.AddDNSSeeds(new DNSSeedData[0])
				// the mainnet genesis (L362)
				.SetGenesis(Genesis(1367394064, 112158625, 0x1e0ffff0));
		}

		protected override NetworkBuilder CreateRegtest()
		{
			return Base(CreateConsensus("7fffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", TimeSpan.FromHours(4), false, true, 30), "rjc")
				// 47 is Luckycoin mainnet's P2PKH byte (L554)
				.SetBase58Bytes(Base58Type.PUBKEY_ADDRESS, new byte[] { 47 })
				.SetBase58Bytes(Base58Type.SCRIPT_ADDRESS, new byte[] { 5 })
				.SetBase58Bytes(Base58Type.SECRET_KEY, new byte[] { 153 })
				.SetBase58Bytes(Base58Type.EXT_PUBLIC_KEY, new byte[] { 0x04, 0x35, 0x87, 0xCF })
				.SetBase58Bytes(Base58Type.EXT_SECRET_KEY, new byte[] { 0x04, 0x35, 0x83, 0x94 })
				// the testnet magic and port (L516-520)
				.SetMagic(0xdcb7c1fc)
				.SetPort(19771)
				.SetRPCPort(19771)
				.SetName("jkc-reg")
				.AddAlias("jkc-regtest")
				.AddAlias("junkcoin-regtest")
				.AddAlias("junkcoin-reg")
				.AddDNSSeeds(new DNSSeedData[0])
				// time 1296688602, nonce 12097647, bits 0x207fffff (L528); the source asserts no hash
				.SetGenesis(Genesis(1296688602, 12097647, 0x207fffff));
		}

		protected override void PostInit()
		{
			RegisterDefaultCookiePath("Junkcoin", new FolderName() { TestnetFolder = "testnet4" });
		}
	}
}
