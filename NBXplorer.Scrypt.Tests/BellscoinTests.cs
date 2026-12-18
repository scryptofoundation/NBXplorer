using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NBitcoin;
using NBitcoin.Altcoins;
using NBXplorer.Scrypt;
using Xunit;

namespace NBXplorer.Scrypt.Tests
{
	public class BellscoinTests
	{
		static Network Main => Bellscoin.Instance.Mainnet;

		// Mainnet blocks read from a Bells Core v3.1.1-rc2 node (getblock <hash> 0, fetched from its peers with
		// getblockfrompeer where the node had not synced that far): block 1, the last block before the AuxPoW and segwit
		// height 144,000, 144,000 itself, the block after it and a recent block.
		public static IEnumerable<object[]> MainnetBlocks() => File.ReadAllLines(Path.Combine("Data", "bells-main-hashes.txt"))
			.Where(l => l.Length > 0).Select(l => l.Split(' ')).Select(p => new object[] { int.Parse(p[0]), p[1] });

		static byte[] Raw(int height) => Convert.FromHexString(File.ReadAllText(Path.Combine("Data", $"bells-main-{height}.hex")).Trim());

		[Fact]
		public void ParametersMatchChainparams()
		{
			Assert.Equal("BELLS", Bellscoin.Instance.CryptoCode);
			Assert.Equal(0xc0c0c0c0u, Main.Magic);
			Assert.Equal(19919, Main.DefaultPort);
			Assert.Equal(8332, Main.RPCPort);
			// getblockhash 0 on our mainnet node, and on a regtest node
			Assert.Equal(uint256.Parse("e5be24df57c43a82d15c2f06bda961296948f8f8eb48501bed1efb929afe0698"), Main.GenesisHash);
			Assert.Equal(uint256.Parse("5b2a3f53f605d62c53e62932dac6925e3d74afa5a4b459745c36d42d0ed26a69"), Main.GetGenesis().Header.HashMerkleRoot);
			Assert.Equal(Money.Coins(88m), Main.GetGenesis().Transactions[0].TotalOut);

			Assert.Equal(new byte[] { 25 }, Main.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
			Assert.Equal(new byte[] { 30 }, Main.GetVersionBytes(Base58Type.SCRIPT_ADDRESS, true));
			Assert.Equal(new byte[] { 153 }, Main.GetVersionBytes(Base58Type.SECRET_KEY, true));
			Assert.Equal(new byte[] { 0x02, 0xFA, 0xCA, 0xFD }, Main.GetVersionBytes(Base58Type.EXT_PUBLIC_KEY, true));
			Assert.Equal(new byte[] { 0x02, 0xFA, 0xC3, 0x98 }, Main.GetVersionBytes(Base58Type.EXT_SECRET_KEY, true));
			Assert.Equal(Money.Coins(92_000_000m), Main.Consensus.MaxSupply);
			Assert.True(Main.Consensus.SupportSegwit);
			Assert.True(Main.Consensus.SupportTaproot);
			Assert.Equal(30, Main.Consensus.CoinbaseMaturity);
			Assert.Equal(TimeSpan.FromSeconds(60), Main.Consensus.PowTargetSpacing);
			Assert.Equal(70016u, Main.MaxP2PVersion);
			Assert.Equal("bells", Main.UriScheme);

			var test = Bellscoin.Instance.Testnet;
			Assert.Equal(0xc3c3c3c3u, test.Magic);
			Assert.Equal(29919, test.DefaultPort);
			Assert.Equal(Main.GenesisHash, test.GenesisHash);
			Assert.Equal(new byte[] { 33 }, test.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
			Assert.Equal(new byte[] { 22 }, test.GetVersionBytes(Base58Type.SCRIPT_ADDRESS, true));

			var reg = Bellscoin.Instance.Regtest;
			// Bitcoin's regtest magic and ports, with its own genesis
			Assert.Equal(Network.RegTest.Magic, reg.Magic);
			Assert.Equal(18444, reg.DefaultPort);
			Assert.Equal(18443, reg.RPCPort);
			Assert.Equal(uint256.Parse("f97be01b640a39ac10c75da8d749bed0b065f25d9b28f51fe8070a6cdf976e1a"), reg.GenesisHash);
			Assert.NotEqual(Network.RegTest.GenesisHash, reg.GenesisHash);
			Assert.Equal(new byte[] { 111 }, reg.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
		}

		[Fact]
		public void AddressesOfEveryType()
		{
			var key = new Key().PubKey;
			Assert.StartsWith("B", key.GetAddress(ScriptPubKeyType.Legacy, Main).ToString());
			Assert.StartsWith("bel1q", key.GetAddress(ScriptPubKeyType.Segwit, Main).ToString());
			Assert.StartsWith("bel1p", key.GetAddress(ScriptPubKeyType.TaprootBIP86, Main).ToString());
			Assert.StartsWith("tbel1q", key.GetAddress(ScriptPubKeyType.Segwit, Bellscoin.Instance.Testnet).ToString());
			Assert.StartsWith("bcrt1q", key.GetAddress(ScriptPubKeyType.Segwit, Bellscoin.Instance.Regtest).ToString());
			var bel = key.GetAddress(ScriptPubKeyType.Segwit, Main).ToString();
			Assert.Equal(bel, BitcoinAddress.Create(bel, Main).ToString());
			Assert.ThrowsAny<FormatException>(() => BitcoinAddress.Create(key.GetAddress(ScriptPubKeyType.Segwit, Network.Main).ToString(), Main));
		}

		[Fact]
		public void ADogecoinAddressIsABellscoinP2sh()
		{
			// research section 8: Bellscoin's P2SH byte is Dogecoin's and Dingocoin's P2PKH byte, so a "D..." string is
			// valid on all three chains, and on Bellscoin it names a script nobody holds.
			var key = new Key().PubKey;
			var doge = key.GetAddress(ScriptPubKeyType.Legacy, Dogecoin.Instance.Mainnet).ToString();
			Assert.StartsWith("D", doge);
			var onBells = BitcoinAddress.Create(doge, Main);
			Assert.IsType<BitcoinScriptAddress>(onBells);
			Assert.NotEqual(key.GetScriptPubKey(ScriptPubKeyType.Legacy), onBells.ScriptPubKey);
			Assert.Equal(doge, key.GetAddress(ScriptPubKeyType.Legacy, Dingocoin.Instance.Mainnet).ToString());
			// and the other way: a Bellscoin P2SH is a Dogecoin P2PKH
			var p2sh = key.ScriptPubKey.Hash.ScriptPubKey.GetDestinationAddress(Main).ToString();
			Assert.IsType<BitcoinPubKeyAddress>(BitcoinAddress.Create(p2sh, Dogecoin.Instance.Mainnet));
		}

		[Fact]
		public void ExtendedKeysAreDogecoins()
		{
			var key = new ExtKey().Neuter();
			Assert.StartsWith("dgub", key.GetWif(Main).ToString());
			Assert.Equal(key.GetWif(Dogecoin.Instance.Mainnet).ToString(), key.GetWif(Main).ToString());
		}

		[Theory]
		[MemberData(nameof(MainnetBlocks))]
		public void ParsesRealMainnetBlocks(int height, string hash)
		{
			var raw = Raw(height);
			var block = Block.Load(raw, Main);
			var aux = Assert.IsType<AuxPowBlock>(block);
			Assert.Equal(uint256.Parse(hash), block.GetHash());
			Assert.Equal(block.Header.HashMerkleRoot, block.GetMerkleRoot().Hash);
			Assert.Equal(raw, block.ToBytes());
			Assert.All(block.Transactions, tx => Assert.IsType<ScryptTransaction>(tx));

			// AuxPoW is allowed from 144,000 (chainparams.cpp:138)
			if (height < 144000)
				Assert.False(aux.HasAuxPow);
			if (aux.HasAuxPow)
			{
				// chain ID 16 under the BIP9 bits
				Assert.Equal(16, aux.ChainId & 0xff);
				var coinbase = aux.AuxPow.Transactions.Inputs[0].ScriptSig.ToBytes();
				Assert.True(IndexOf(coinbase, new byte[] { 0xfa, 0xbe, 0x6d, 0x6d }) >= 0);
			}
		}

		// The parent chain (Litecoin) has segwit, so a merge-mined block's parent coinbase may carry a witness, which Bells
		// Core reads. No mined block sampled has one (pools send the coinbase without it), so a real block's parent coinbase is given the 32-byte reserved value a Litecoin coinbase holds. The txid,
		// and so the merkle branch and the block hash, do not change, and the block reads back the same.
		[Theory]
		[InlineData(144000)]
		[InlineData(1366000)]
		public void AParentCoinbaseWithAWitnessParses(int height)
		{
			var block = Assert.IsType<AuxPowBlock>(Block.Load(Raw(height), Main));
			Assert.False(block.AuxPow.Transactions.HasWitness);
			var txid = block.AuxPow.Transactions.GetHash();
			block.AuxPow.Transactions.Inputs[0].WitScript = new WitScript(new[] { new byte[32] }, true);
			Assert.True(block.AuxPow.Transactions.HasWitness);
			var bytes = block.ToBytes();
			Assert.Equal(Raw(height).Length + 2 + 1 + 1 + 32, bytes.Length);

			var read = Assert.IsType<AuxPowBlock>(Block.Load(bytes, Main));
			Assert.True(read.AuxPow.Transactions.HasWitness);
			Assert.Equal(txid, read.AuxPow.Transactions.GetHash());
			Assert.Equal(block.GetHash(), read.GetHash());
			Assert.Equal(block.Transactions.Select(t => t.GetHash()), read.Transactions.Select(t => t.GetHash()));
			Assert.True(read.CheckMerkleRoot());
		}

		[Fact]
		public void DustAndFeesAreBitcoinCores()
		{
			var key = new Key().PubKey;
			var factory = Main.Consensus.ConsensusFactory;
			TxOut Out(Script spk) { var o = factory.CreateTxOut(); o.ScriptPubKey = spk; return o; }
			Assert.Equal(Money.Satoshis(546), Out(key.GetScriptPubKey(ScriptPubKeyType.Legacy)).GetDustThreshold());
			Assert.Equal(Money.Satoshis(294), Out(key.GetScriptPubKey(ScriptPubKeyType.Segwit)).GetDustThreshold());

			var policy = Main.CreateTransactionBuilder().StandardTransactionPolicy;
			Assert.Equal(Money.Satoshis(1000), policy.MinRelayTxFee.GetFee(1000));
			Assert.True(policy.MaxTxFee.GetFee(1_000_000) <= Main.Consensus.MaxSupply);
		}

		[Fact]
		public void SignsWithBitcoinsHash()
		{
			Assert.Null(Bellscoin.Factory.SignatureHashPrefix);
			var key = new Key();
			var spent = new TxOut(Money.Coins(10m), key.PubKey.GetScriptPubKey(ScriptPubKeyType.Segwit));
			var tx = Main.CreateTransaction();
			tx.Inputs.Add(new OutPoint(uint256.One, 0));
			tx.Outputs.Add(Money.Coins(9.99m), new Key().PubKey.GetScriptPubKey(ScriptPubKeyType.Segwit));
			var btc = Transaction.Load(tx.ToBytes(), Network.Main);
			Assert.Equal(btc.GetSignatureHash(spent.ScriptPubKey.WitHash.ScriptPubKey, 0, SigHash.All, spent, HashVersion.WitnessV0),
				tx.GetSignatureHash(spent.ScriptPubKey.WitHash.ScriptPubKey, 0, SigHash.All, spent, HashVersion.WitnessV0));
		}

		[Fact]
		public void HandshakeAsksForWitness()
		{
			Assert.True(Main.Consensus.ConsensusFactory.GetProtocolCapabilities(Bellscoin.ProtocolVersion).SupportWitness);
		}

		[Fact]
		public void RegisteredInTheExplorer()
		{
			var provider = new NBXplorerNetworkProvider(ChainName.Mainnet);
			var main = provider.GetBELLS();
			Assert.NotNull(main);
			Assert.Equal(new KeyPath("762'"), main.CoinType);
			Assert.Same(Main, main.NBitcoinNetwork);
			Assert.Equal(30000, main.MinRPCVersion);
			Assert.Equal(Bellscoin.MainnetBlock1, main.Block1Hash);
			Assert.Equal(new KeyPath("1'"), new NBXplorerNetworkProvider(ChainName.Regtest).GetBELLS().CoinType);
			var dgub = new ExtKey().Neuter().GetWif(Main).ToString();
			var segwit = main.DerivationStrategyFactory.Parse(dgub);
			Assert.NotNull(segwit);
			Assert.NotNull(main.DerivationStrategyFactory.Parse(dgub + "-[legacy]"));
			// Dogecoin's and Bitcoin's regtest share Bellscoin regtest's magic; all load in one process
			Assert.NotNull(new NBXplorerNetworkProvider(ChainName.Regtest).GetDOGE());
			Assert.NotNull(new NBXplorerNetworkProvider(ChainName.Regtest).GetBTC());
		}

		static int IndexOf(byte[] haystack, byte[] needle)
		{
			for (int i = 0; i <= haystack.Length - needle.Length; i++)
				if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
					return i;
			return -1;
		}
	}
}
