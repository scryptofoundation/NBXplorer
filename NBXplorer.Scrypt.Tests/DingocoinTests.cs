using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NBitcoin;
using NBitcoin.Altcoins;
using NBitcoin.Protocol;
using NBXplorer.Scrypt;
using Xunit;

namespace NBXplorer.Scrypt.Tests
{
	public class DingocoinTests
	{
		static Network Main => Dingocoin.Instance.Mainnet;

		// Mainnet blocks read from a synced Dingocoin Core v1.18.2.0 node (getblock <hash> 0), one per era:
		// legacy (1, 4999), chain ID without AuxPoW (7500), AuxPoW chain ID 0x62 (264999), 0x32 (265000),
		// the V18 hard fork (2254540) and a recent block (2882000).
		public static IEnumerable<object[]> MainnetBlocks() => File.ReadAllLines(Path.Combine("Data", "dingo-main-hashes.txt"))
			.Where(l => l.Length > 0).Select(l => l.Split(' ')).Select(p => new object[] { int.Parse(p[0]), p[1] });

		static byte[] Raw(int height) => Convert.FromHexString(File.ReadAllText(Path.Combine("Data", $"dingo-main-{height}.hex")).Trim());

		[Fact]
		public void ParametersMatchChainparams()
		{
			Assert.Equal("DINGO", Dingocoin.Instance.CryptoCode);
			Assert.Equal(0xc1c1c1c1u, Main.Magic);
			Assert.Equal(33117, Main.DefaultPort);
			Assert.Equal(34646, Main.RPCPort);
			Assert.Equal(uint256.Parse("1a91e3dace36e2be3bf030a65679fe821aa1d6ef92e7c9902eb318182c355691"), Main.GenesisHash);
			Assert.Equal(new byte[] { 30 }, Main.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
			Assert.Equal(new byte[] { 22 }, Main.GetVersionBytes(Base58Type.SCRIPT_ADDRESS, true));
			Assert.Equal(new byte[] { 158 }, Main.GetVersionBytes(Base58Type.SECRET_KEY, true));
			Assert.Equal(new byte[] { 0x02, 0xFA, 0xCA, 0xFD }, Main.GetVersionBytes(Base58Type.EXT_PUBLIC_KEY, true));
			Assert.Equal(Money.Coins(10_000_000_000m), Main.Consensus.MaxSupply);
			Assert.False(Main.Consensus.SupportSegwit);
			Assert.Equal(240, Main.Consensus.CoinbaseMaturity);
			Assert.Equal(70144u, Main.MaxP2PVersion);

			var test = Dingocoin.Instance.Testnet;
			Assert.Equal(0xdad7b1dcu, test.Magic);
			Assert.Equal(43119, test.DefaultPort);
			Assert.Equal(44556, test.RPCPort);
			Assert.Equal(uint256.Parse("9d060aaabcb8ab8e88c4d20be01f36d727ed3eb03d97e50ac585c5d6ec4bc8cb"), test.GenesisHash);

			var reg = Dingocoin.Instance.Regtest;
			Assert.Equal(0xdab5bffau, reg.Magic);
			Assert.Equal(18444, reg.DefaultPort);
			Assert.Equal(18332, reg.RPCPort);
			Assert.Equal(uint256.Parse("3d2160a3b5dc4a9d62e7e66a295f70313ac808440ef7400d6c0772171ce973a5"), reg.GenesisHash);
			Assert.Equal(60, reg.Consensus.CoinbaseMaturity);
			Assert.Equal(70144u, reg.MaxP2PVersion);
		}

		[Fact]
		public void SharesDogecoinGenesisAndAddressesOnMainnet()
		{
			// The look-alike-wallet risk is real: same genesis, same key gives the same address string.
			Assert.Equal(Dogecoin.Instance.Mainnet.GenesisHash, Main.GenesisHash);
			var key = new Key();
			Assert.Equal(key.PubKey.GetAddress(ScriptPubKeyType.Legacy, Dogecoin.Instance.Mainnet).ToString(),
						 key.PubKey.GetAddress(ScriptPubKeyType.Legacy, Main).ToString());
			Assert.NotEqual(Dogecoin.Instance.Mainnet.Magic, Main.Magic);
		}

		[Fact]
		public void BitcoinSegwitAddressIsNotDingocoin()
		{
			var bc1 = new Key().PubKey.GetAddress(ScriptPubKeyType.Segwit, Network.Main).ToString();
			Assert.ThrowsAny<FormatException>(() => BitcoinAddress.Create(bc1, Main));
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

			// Versions seen on chain (research section 4)
			Assert.Equal(height < 7500 ? 0x62 : height < 265000 ? 0x62 : 0x32, aux.ChainId);
			Assert.Equal(height > 7500, aux.HasAuxPow);
			if (aux.HasAuxPow)
			{
				// the proof commits to this block: the parent coinbase carries the merged-mining marker
				var coinbase = aux.AuxPow.Transactions.Inputs[0].ScriptSig.ToBytes();
				Assert.True(IndexOf(coinbase, new byte[] { 0xfa, 0xbe, 0x6d, 0x6d }) >= 0);
			}
			Assert.All(block.Transactions, tx => Assert.IsType<ScryptTransaction>(tx));
		}

		[Fact]
		public void ParsesHeadersMessageWithAuxPow()
		{
			// Build a P2P headers message by hand from the raw blocks: for each, header and AuxPoW bytes, then a zero tx count.
			var heights = new[] { 4999, 264999, 265000, 2254540, 2882000 };
			var ms = new MemoryStream();
			ms.WriteByte((byte)heights.Length);
			var expected = new List<uint256>();
			foreach (var h in heights)
			{
				var raw = Raw(h);
				var block = Block.Load(raw, Main);
				var txBytes = new VarInt((ulong)block.Transactions.Count).ToBytes().Length + block.Transactions.Sum(t => t.ToBytes().Length);
				ms.Write(raw, 0, raw.Length - txBytes);
				ms.WriteByte(0);
				expected.Add(block.GetHash());
			}
			var payload = (AuxPowHeadersPayload)Main.Consensus.ConsensusFactory.CreatePayload("headers");
			payload.ReadWrite(new BitcoinStream(ms.ToArray()) { ConsensusFactory = Main.Consensus.ConsensusFactory });
			Assert.Equal(expected, payload.Headers.Select(h => h.GetHash()).ToList());
			Assert.Equal(new[] { false, true, true, true, true }, payload.Blocks.Select(b => b.HasAuxPow).ToArray());

			// and it writes the same bytes back
			var written = new MemoryStream();
			payload.ReadWrite(new BitcoinStream(written, true) { ConsensusFactory = Main.Consensus.ConsensusFactory });
			Assert.Equal(ms.ToArray(), written.ToArray());
		}

		[Fact]
		public void HandshakeSendsNothingBeforeVerack()
		{
			var caps = Main.Consensus.ConsensusFactory.GetProtocolCapabilities(Dingocoin.ProtocolVersion);
			Assert.False(caps.SupportAddrv2);
			Assert.False(caps.SupportWitness);
		}

		[Fact]
		public void DustIsOneDingo()
		{
			var spk = new Key().PubKey.GetScriptPubKey(ScriptPubKeyType.Legacy);
			var factory = Main.Consensus.ConsensusFactory;
			var below = factory.CreateTxOut(); below.Value = Money.Coins(0.99999999m); below.ScriptPubKey = spk;
			var at = factory.CreateTxOut(); at.Value = Money.Coins(1m); at.ScriptPubKey = spk;
			Assert.True(below.IsDust());
			Assert.False(at.IsDust());
		}

		[Fact]
		public void FeeRatesDoNotOverflow()
		{
			var builder = Main.CreateTransactionBuilder();
			var max = builder.StandardTransactionPolicy.MaxTxFee;
			var min = builder.StandardTransactionPolicy.MinRelayTxFee;
			Assert.Equal(Money.Coins(1m), min.GetFee(1000));
			// the largest standard transaction is 100 kB; a 1 MB one must still not overflow
			Assert.Equal(Money.Coins(10_000_000_000m), max.GetFee(1_000_000));
			Assert.True(max.GetFee(1_000_000) <= Main.Consensus.MaxSupply);
		}

		[Fact]
		public void PsbtTakesAmountsAboveBitcoinsBound()
		{
			// 1 billion DINGO is about 11,800 USD: an ordinary amount, far above 21 million.
			var key = new Key();
			var spk = key.PubKey.GetScriptPubKey(ScriptPubKeyType.Legacy);
			var tx = Main.CreateTransaction();
			tx.Inputs.Add(new OutPoint(uint256.One, 0));
			tx.Outputs.Add(Money.Coins(1_000_000_000m), spk);
			var psbt = PSBT.FromTransaction(tx, Main);
			var prev = Main.CreateTransaction();
			prev.Outputs.Add(Money.Coins(1_000_000_001m), spk);
			psbt.Inputs[0].NonWitnessUtxo = prev;
			psbt.Inputs[0].PrevOut.Hash = prev.GetHash();
			var back = PSBT.Parse(psbt.ToBase64(), Main);
			Assert.Equal(Money.Coins(1_000_000_000m), back.Outputs[0].Value);
		}

		[Fact]
		public void RegisteredInTheExplorer()
		{
			var main = new NBXplorerNetworkProvider(ChainName.Mainnet).GetDINGO();
			Assert.NotNull(main);
			Assert.Equal(new KeyPath("3'"), main.CoinType);
			Assert.Same(Main, main.NBitcoinNetwork);
			Assert.Equal(new KeyPath("1'"), new NBXplorerNetworkProvider(ChainName.Regtest).GetDINGO().CoinType);
			// A legacy-only chain: the strategy factory refuses segwit.
			var xpub = new ExtKey().Neuter().GetWif(Main).ToString();
			Assert.ThrowsAny<Exception>(() => main.DerivationStrategyFactory.Parse(xpub));
			Assert.NotNull(main.DerivationStrategyFactory.Parse(xpub + "-[legacy]"));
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
