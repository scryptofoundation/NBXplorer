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
	public class JunkcoinTests
	{
		static Network Main => Junkcoin.Instance.Mainnet;

		// Mainnet blocks fetched over P2P from a synced Junkcoin Core v4.0.3.1 node as the indexer asks for them
		// (MSG_WITNESS_BLOCK, no MWEB flag): block 1, the last block before the AuxPoW height 173000, 173000 itself,
		// the first merge-mined block (173004), the segwit height (1145000), the MWEB height (1165000), the block after
		// it and a recent block (1267800).
		public static IEnumerable<object[]> MainnetBlocks() => File.ReadAllLines(Path.Combine("Data", "jkc-main-hashes.txt"))
			.Where(l => l.Length > 0).Select(l => l.Split(' ')).Select(p => new object[] { int.Parse(p[0]), p[1] });

		static byte[] Raw(int height) => Convert.FromHexString(File.ReadAllText(Path.Combine("Data", $"jkc-main-{height}.hex")).Trim());

		[Fact]
		public void ParametersMatchChainparams()
		{
			Assert.Equal("JKC", Junkcoin.Instance.CryptoCode);
			Assert.Equal(0xdbb6c0fbu, Main.Magic);
			Assert.Equal(9771, Main.DefaultPort);
			// the bundle's RPC port: the node's own default equals the P2P port
			Assert.Equal(9772, Main.RPCPort);
			var merkle = Main.GetGenesis().Header.HashMerkleRoot.ToString();
			Assert.StartsWith("3de124b0", merkle);
			Assert.EndsWith("aca1dbc8", merkle);
			Assert.Equal(uint256.Parse("a2effa738145e377e08a61d76179c21703e13e48910b30a2a87f0dfe794b64c6"), Main.GenesisHash);

			Assert.Equal(new byte[] { 16 }, Main.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
			Assert.Equal(new byte[] { 5 }, Main.GetVersionBytes(Base58Type.SCRIPT_ADDRESS, true));
			Assert.Equal(new byte[] { 144 }, Main.GetVersionBytes(Base58Type.SECRET_KEY, true));
			Assert.Equal(new byte[] { 0x04, 0x88, 0xB2, 0x1E }, Main.GetVersionBytes(Base58Type.EXT_PUBLIC_KEY, true));
			Assert.Equal(Money.Coins(54_000_000m), Main.Consensus.MaxSupply);
			Assert.True(Main.Consensus.SupportSegwit);
			Assert.True(Main.Consensus.SupportTaproot);
			Assert.Equal(70, Main.Consensus.CoinbaseMaturity);
			Assert.Equal(70015u, Main.MaxP2PVersion);

			var test = Junkcoin.Instance.Testnet;
			Assert.Equal(0xdcb7c1fcu, test.Magic);
			Assert.Equal(19771, test.DefaultPort);
			Assert.Equal(Main.GenesisHash, test.GenesisHash);
			Assert.Equal(30, test.Consensus.CoinbaseMaturity);

			var reg = Junkcoin.Instance.Regtest;
			Assert.Equal(test.Magic, reg.Magic);
			Assert.Equal(19771, reg.DefaultPort);
			// not asserted in the source; computed in the research, to be confirmed by a regtest node
			Assert.Equal(uint256.Parse("59a6b6f4a78bb6e40d94e8b2b307634fff85d84d5073d33e4350911533b950b0"), reg.GenesisHash);
			Assert.Equal(new byte[] { 47 }, reg.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
			Assert.Equal(new byte[] { 153 }, reg.GetVersionBytes(Base58Type.SECRET_KEY, true));
		}

		[Fact]
		public void AddressesOfEveryType()
		{
			var key = new Key().PubKey;
			Assert.StartsWith("7", key.GetAddress(ScriptPubKeyType.Legacy, Main).ToString());
			Assert.StartsWith("jc1q", key.GetAddress(ScriptPubKeyType.Segwit, Main).ToString());
			Assert.StartsWith("jc1p", key.GetAddress(ScriptPubKeyType.TaprootBIP86, Main).ToString());
			Assert.StartsWith("tjc1q", key.GetAddress(ScriptPubKeyType.Segwit, Junkcoin.Instance.Testnet).ToString());
			Assert.StartsWith("rjc1q", key.GetAddress(ScriptPubKeyType.Segwit, Junkcoin.Instance.Regtest).ToString());
			// round trip, and no Bitcoin or Litecoin bech32
			var jc = key.GetAddress(ScriptPubKeyType.Segwit, Main).ToString();
			Assert.Equal(jc, BitcoinAddress.Create(jc, Main).ToString());
			Assert.ThrowsAny<FormatException>(() => BitcoinAddress.Create(key.GetAddress(ScriptPubKeyType.Segwit, Network.Main).ToString(), Main));
			Assert.ThrowsAny<FormatException>(() => BitcoinAddress.Create(key.GetAddress(ScriptPubKeyType.Segwit, Litecoin.Instance.Mainnet).ToString(), Main));
		}

		[Fact]
		public void BitcoinLuckycoinAndJunkcoinShareP2shAndXpub()
		{
			var key = new ExtKey().Neuter();
			Assert.Equal(key.GetWif(Network.Main).ToString(), key.GetWif(Main).ToString());
			Assert.Equal(key.GetWif(Luckycoin.Instance.Mainnet).ToString(), key.GetWif(Main).ToString());
			var p2sh = key.PubKey.ScriptPubKey.Hash.ScriptPubKey;
			Assert.Equal(p2sh.GetDestinationAddress(Network.Main).ToString(), p2sh.GetDestinationAddress(Main).ToString());
			Assert.Equal(p2sh.GetDestinationAddress(Luckycoin.Instance.Mainnet).ToString(), p2sh.GetDestinationAddress(Main).ToString());
		}

		// As for Bellscoin: no mined parent coinbase found with a witness, so a real block's is given the 32-byte reserved
		// value of a Litecoin coinbase; it reads back with the same hashes.
		[Theory]
		[InlineData(173004)]
		[InlineData(1267800)]
		public void AParentCoinbaseWithAWitnessParses(int height)
		{
			var block = Assert.IsType<AuxPowBlock>(Block.Load(Raw(height), Main));
			Assert.False(block.AuxPow.Transactions.HasWitness);
			var txid = block.AuxPow.Transactions.GetHash();
			block.AuxPow.Transactions.Inputs[0].WitScript = new WitScript(new[] { new byte[32] }, true);
			var bytes = block.ToBytes();
			Assert.Equal(Raw(height).Length + 2 + 1 + 1 + 32, bytes.Length);

			var read = Assert.IsType<AuxPowBlock>(Block.Load(bytes, Main));
			Assert.True(read.AuxPow.Transactions.HasWitness);
			Assert.Equal(txid, read.AuxPow.Transactions.GetHash());
			Assert.Equal(block.GetHash(), read.GetHash());
			Assert.Equal(block.Transactions.Select(t => t.GetHash()), read.Transactions.Select(t => t.GetHash()));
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

			Assert.Equal(0x2020, aux.ChainId);
			// AuxPoW is allowed from 173000 and the first merge-mined block is 173004 (validation.cpp:3767-3771)
			Assert.Equal(height >= 173004, aux.HasAuxPow);
			if (aux.HasAuxPow)
			{
				var coinbase = aux.AuxPow.Transactions.Inputs[0].ScriptSig.ToBytes();
				Assert.True(IndexOf(coinbase, new byte[] { 0xfa, 0xbe, 0x6d, 0x6d }) >= 0);
			}
			Assert.All(block.Transactions, tx => Assert.IsType<ScryptTransaction>(tx));

			// From the segwit height the coinbase carries a witness and a witness commitment.
			Assert.Equal(height >= 1145000, block.Transactions[0].HasWitness);
			if (height >= 1145000)
				Assert.Equal(block.Header.HashMerkleRoot, block.GetMerkleRoot().Hash);

			// From the MWEB height the last transaction is the HogEx: it pays one witness version 8 output that holds
			// the coins in MWEB. Over P2P it comes without its MWEB flag.
			if (height >= 1165000)
			{
				var hogEx = block.Transactions.Last();
				Assert.True(block.Transactions.Count >= 2);
				var spk = hogEx.Outputs[0].ScriptPubKey.ToBytes();
				Assert.Equal((byte)OpcodeType.OP_8, spk[0]);
				Assert.Equal(34, spk.Length);
			}
		}

		[Fact]
		public void DustFollowsBitcoinsRuleAtThirtySatoshisAVbyte()
		{
			var key = new Key().PubKey;
			var factory = Main.Consensus.ConsensusFactory;
			TxOut Out(Script spk) { var o = factory.CreateTxOut(); o.ScriptPubKey = spk; return o; }
			Assert.Equal(Money.Satoshis(5460), Out(key.GetScriptPubKey(ScriptPubKeyType.Legacy)).GetDustThreshold());
			Assert.Equal(Money.Satoshis(2940), Out(key.GetScriptPubKey(ScriptPubKeyType.Segwit)).GetDustThreshold());

			var policy = Main.CreateTransactionBuilder().StandardTransactionPolicy;
			Assert.Equal(Money.Satoshis(1000), policy.MinRelayTxFee.GetFee(1000));
			Assert.True(policy.MaxTxFee.GetFee(1_000_000) <= Main.Consensus.MaxSupply);
		}

		[Fact]
		public void SignsWithBitcoinsHash()
		{
			Assert.Null(Junkcoin.Factory.SignatureHashPrefix);
			var key = new Key();
			var spent = new TxOut(Money.Coins(10m), key.PubKey.GetScriptPubKey(ScriptPubKeyType.Segwit));
			var tx = Main.CreateTransaction();
			tx.Inputs.Add(new OutPoint(uint256.One, 0));
			tx.Outputs.Add(Money.Coins(9.99m), new Key().PubKey.GetScriptPubKey(ScriptPubKeyType.Legacy));
			var btc = Transaction.Load(tx.ToBytes(), Network.Main);
			Assert.Equal(btc.GetSignatureHash(spent.ScriptPubKey.WitHash.ScriptPubKey, 0, SigHash.All, spent, HashVersion.WitnessV0),
				tx.GetSignatureHash(spent.ScriptPubKey.WitHash.ScriptPubKey, 0, SigHash.All, spent, HashVersion.WitnessV0));
		}

		[Fact]
		public void HandshakeAsksForWitnessAndNotAddrv2()
		{
			var caps = Main.Consensus.ConsensusFactory.GetProtocolCapabilities(Junkcoin.ProtocolVersion);
			Assert.False(caps.SupportAddrv2);
			Assert.True(caps.SupportWitness);
		}

		[Fact]
		public void UserAgentPassesTheNodesPeerFilter()
		{
			// The node keeps a peer only if its sanitized user agent contains "JKC:3.1.1" or "JunkcoinCore:4."
			var jkc = new NBXplorerNetworkProvider(ChainName.Mainnet).GetJKC();
			var agent = "NBXplorer-" + 12345 + jkc.UserAgentSuffix;
			Assert.Contains("JunkcoinCore:4.", agent);
			Assert.StartsWith("NBXplorer-", agent);
			// SanitizeString's default safe characters (util/strencodings.cpp): the node sees the agent unchanged
			const string safe = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,;-_/:?@()";
			Assert.All(agent, c => Assert.Contains(c, safe));
			Assert.Null(new NBXplorerNetworkProvider(ChainName.Mainnet).GetLTC().UserAgentSuffix);
		}

		[Fact]
		public void RegisteredInTheExplorer()
		{
			var provider = new NBXplorerNetworkProvider(ChainName.Mainnet);
			var main = provider.GetJKC();
			Assert.NotNull(main);
			Assert.Equal(new KeyPath("0'"), main.CoinType);
			Assert.Same(Main, main.NBitcoinNetwork);
			Assert.Equal(new KeyPath("1'"), new NBXplorerNetworkProvider(ChainName.Regtest).GetJKC().CoinType);
			// Segwit is live: the strategy factory takes every script type.
			var xpub = new ExtKey().Neuter().GetWif(Main).ToString();
			Assert.NotNull(main.DerivationStrategyFactory.Parse(xpub));
			Assert.NotNull(main.DerivationStrategyFactory.Parse(xpub + "-[legacy]"));
			Assert.NotNull(main.DerivationStrategyFactory.Parse(xpub + "-[p2sh]"));
			// Three chains with one magic in one process
			Assert.NotNull(provider.GetLTC());
			Assert.NotNull(provider.GetLKY());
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
