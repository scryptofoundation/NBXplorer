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
	public class LuckycoinTests
	{
		static Network Main => Luckycoin.Instance.Mainnet;
		static Network Reg => Luckycoin.Instance.Regtest;

		// Mainnet blocks read from a synced Luckycoin Core v5.0.1 node (getblock <hash> 0): legacy (1), digishield
		// (69360), chain id 0x2013 without AuxPoW on both sides of the AuxPoW height 176000 (175999, 176000), merge-mined
		// blocks just before and at the chain id signature height 276500, the block holding the signature test vector
		// (1227022) and a recent block (1227500).
		public static IEnumerable<object[]> MainnetBlocks() => File.ReadAllLines(Path.Combine("Data", "lky-main-hashes.txt"))
			.Where(l => l.Length > 0).Select(l => l.Split(' ')).Select(p => new object[] { int.Parse(p[0]), p[1] });

		static byte[] Raw(int height) => Convert.FromHexString(File.ReadAllText(Path.Combine("Data", $"lky-main-{height}.hex")).Trim());

		// Research section 4.1: a mainnet P2PKH spend, one input, SIGHASH_ALL, valid only with the chain id prefix.
		static readonly uint256 VectorTxId = uint256.Parse("a0e6ca58a0ccb51fc960025d26f4b7abe5a6360856cf0b39245e1c8cabaa2687");
		static readonly TxOut VectorSpent = new TxOut(Money.Satoshis(1_045_920_480L),
			Script.FromHex("76a9149fda481fb87011ee278e24a5bf008b8c54a93c9c88ac"));

		static Transaction VectorTx(Network network)
		{
			var tx = Block.Load(Raw(1227022), Main).Transactions.Single(t => t.GetHash() == VectorTxId);
			return network.Consensus.ConsensusFactory.CreateTransaction().Also(t => t.FromBytes(tx.ToBytes()));
		}

		[Fact]
		public void ParametersMatchChainparams()
		{
			Assert.Equal("LKY", Luckycoin.Instance.CryptoCode);
			Assert.Equal(0xdbb6c0fbu, Main.Magic);
			Assert.Equal(9917, Main.DefaultPort);
			Assert.Equal(9918, Main.RPCPort);
			Assert.Equal(uint256.Parse("9b7bce58999062b63bfb18586813c42491fa32f4591d8d3043cb4fa9e551541b"), Main.GenesisHash);
			Assert.Equal(uint256.Parse("6f80efd038566e1e3eab3e1d38131604d06481e77f2462235c6a9a94b1f8abf9"),
				Main.GetGenesis().Header.HashMerkleRoot);
			Assert.Equal(new byte[] { 47 }, Main.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
			Assert.Equal(new byte[] { 5 }, Main.GetVersionBytes(Base58Type.SCRIPT_ADDRESS, true));
			Assert.Equal(new byte[] { 175 }, Main.GetVersionBytes(Base58Type.SECRET_KEY, true));
			Assert.Equal(new byte[] { 0x04, 0x88, 0xB2, 0x1E }, Main.GetVersionBytes(Base58Type.EXT_PUBLIC_KEY, true));
			Assert.Equal(Money.Coins(20_000_000m), Main.Consensus.MaxSupply);
			Assert.False(Main.Consensus.SupportSegwit);
			Assert.Equal(70, Main.Consensus.CoinbaseMaturity);
			Assert.Equal(70015u, Main.MaxP2PVersion);

			var test = Luckycoin.Instance.Testnet;
			Assert.Equal(0xdcb7c1fcu, test.Magic);
			Assert.Equal(19917, test.DefaultPort);
			Assert.Equal(19918, test.RPCPort);
			Assert.Equal(uint256.Parse("324635c8e36f663b0adb126a21ad0bd7fa43cc5c5f15aec992bf4dde650bc0ea"), test.GenesisHash);

			Assert.Equal(0xddb8c2fdu, Reg.Magic);
			Assert.Equal(29917, Reg.DefaultPort);
			Assert.Equal(29918, Reg.RPCPort);
			Assert.Equal(test.GenesisHash, Reg.GenesisHash);
			Assert.Equal(new byte[] { 113 }, Reg.GetVersionBytes(Base58Type.PUBKEY_ADDRESS, true));
			Assert.Equal(70, Reg.Consensus.CoinbaseMaturity);
		}

		[Fact]
		public void ChainIdIsSerializedAsTheNodeHashesIt()
		{
			// "LAVIVER_NIOCYKCUL" and 15 zero bytes: uint256S("0x4c55434b...414c") in little-endian order
			Assert.Equal("4c4156495645525f4e494f43594b43554c000000000000000000000000000000",
				Convert.ToHexString(Luckycoin.ChainId.ToBytes()).ToLowerInvariant());
			Assert.Equal(Luckycoin.ChainId.ToBytes(), Luckycoin.MainnetFactory.SignatureHashPrefix);
			Assert.Null(Luckycoin.TestFactory.SignatureHashPrefix);
		}

		[Fact]
		public void SharesMagicButNotGenesisWithLitecoinAndDogecoinTestnet()
		{
			// The handshake cannot tell these apart; the explorer must be wired to the right node.
			Assert.Equal(Litecoin.Instance.Mainnet.Magic, Main.Magic);
			Assert.NotEqual(Litecoin.Instance.Mainnet.GenesisHash, Main.GenesisHash);
			Assert.Equal(Dogecoin.Instance.Testnet.Magic, Luckycoin.Instance.Testnet.Magic);
			Assert.NotEqual(Dogecoin.Instance.Testnet.GenesisHash, Luckycoin.Instance.Testnet.GenesisHash);
		}

		[Fact]
		public void BitcoinAndLuckycoinShareP2shAndXpubButNotP2pkh()
		{
			var key = new ExtKey();
			Assert.Equal(key.Neuter().GetWif(Network.Main).ToString(), key.Neuter().GetWif(Main).ToString());
			var p2sh = key.Neuter().PubKey.ScriptPubKey.Hash.ScriptPubKey;
			Assert.Equal(p2sh.GetDestinationAddress(Network.Main).ToString(), p2sh.GetDestinationAddress(Main).ToString());
			var p2pkh = key.Neuter().PubKey.GetAddress(ScriptPubKeyType.Legacy, Main).ToString();
			Assert.Contains(p2pkh[0], "KL"); // version 47 (chainparams.cpp:166)
			Assert.ThrowsAny<FormatException>(() => BitcoinAddress.Create(p2pkh, Litecoin.Instance.Mainnet));
			var bc1 = key.Neuter().PubKey.GetAddress(ScriptPubKeyType.Segwit, Network.Main).ToString();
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

			Assert.Equal(height < 175999 ? 0 : 0x2013, aux.ChainId);
			Assert.Equal(height >= 276499, aux.HasAuxPow);
			if (aux.HasAuxPow)
			{
				var coinbase = aux.AuxPow.Transactions.Inputs[0].ScriptSig.ToBytes();
				Assert.True(IndexOf(coinbase, new byte[] { 0xfa, 0xbe, 0x6d, 0x6d }) >= 0);
			}
			Assert.All(block.Transactions, tx => Assert.IsType<ScryptTransaction>(tx));
		}

		[Fact]
		public void MainnetSignatureHashCarriesTheChainId()
		{
			var lky = VectorTx(Main);
			var btc = Transaction.Load(lky.ToBytes(), Network.Main);
			// SHA256d of the preimage, in hashing byte order (research section 4.1)
			Assert.Equal("28cabc30d380a56043b55c2940754c627d9c758f20b4bb3820644e7653b6c636",
				Hex(lky.GetSignatureHash(VectorSpent.ScriptPubKey, 0, SigHash.All, VectorSpent, HashVersion.Original)));
			Assert.Equal("7902a67c1f709e6e2a4f2b489dd242c0da986dcf9d1a6ca1025b099e833550a3",
				Hex(btc.GetSignatureHash(VectorSpent.ScriptPubKey, 0, SigHash.All, VectorSpent, HashVersion.Original)));

			// The real signature verifies under Luckycoin's rule and not under Bitcoin's.
			Assert.True(lky.Inputs.AsIndexedInputs().First().VerifyScript(VectorSpent, out var err), err.ToString());
			Assert.False(btc.Inputs.AsIndexedInputs().First().VerifyScript(VectorSpent, out _));
		}

		[Fact]
		public void RegtestSignsWithBitcoinsHash()
		{
			// Regtest and the private testnet stay below height 276500, where the node hashes as Bitcoin does.
			var reg = VectorTx(Reg);
			Assert.Equal("7902a67c1f709e6e2a4f2b489dd242c0da986dcf9d1a6ca1025b099e833550a3",
				Hex(reg.GetSignatureHash(VectorSpent.ScriptPubKey, 0, SigHash.All, VectorSpent, HashVersion.Original)));
		}

		[Fact]
		public void PsbtSignedOnMainnetVerifiesOnlyWithTheChainId()
		{
			var key = new Key();
			var spk = key.PubKey.GetScriptPubKey(ScriptPubKeyType.Legacy);
			var prev = Main.CreateTransaction();
			prev.Inputs.Add(new OutPoint(uint256.One, 0));
			prev.Outputs.Add(Money.Coins(100m), spk);
			var tx = Main.CreateTransaction();
			tx.Inputs.Add(new OutPoint(prev, 0));
			tx.Outputs.Add(Money.Coins(99.9m), new Key().PubKey.GetScriptPubKey(ScriptPubKeyType.Legacy));

			var psbt = PSBT.FromTransaction(tx, Main);
			psbt.Inputs[0].NonWitnessUtxo = prev;
			psbt = PSBT.Parse(psbt.ToBase64(), Main);
			psbt.SignWithKeys(key);
			psbt.Finalize();
			var signed = psbt.ExtractTransaction();
			Assert.IsType<ScryptTransaction>(signed);

			var spent = prev.Outputs[0];
			Assert.True(signed.Inputs.AsIndexedInputs().First().VerifyScript(spent, out var err), err.ToString());
			// The same bytes under Bitcoin's hash (regtest's rule) fail: the signature commits to the chain id.
			var asReg = Transaction.Load(signed.ToBytes(), Reg);
			Assert.False(asReg.Inputs.AsIndexedInputs().First().VerifyScript(spent, out _));
		}

		[Fact]
		public void MainnetRefusesWitnessSignatureHashes()
		{
			var tx = Main.CreateTransaction();
			tx.Inputs.Add(new OutPoint(uint256.One, 0));
			var spent = new TxOut(Money.Coins(1m), new Key().PubKey.WitHash.ScriptPubKey);
			Assert.Throws<NotSupportedException>(() =>
				tx.GetSignatureHash(spent.ScriptPubKey, 0, SigHash.All, spent, HashVersion.WitnessV0, null));
		}

		[Fact]
		public void DustAndFees()
		{
			var spk = new Key().PubKey.GetScriptPubKey(ScriptPubKeyType.Legacy);
			var factory = Main.Consensus.ConsensusFactory;
			var below = factory.CreateTxOut(); below.Value = Money.Coins(0.00999999m); below.ScriptPubKey = spk;
			var at = factory.CreateTxOut(); at.Value = Money.Coins(0.01m); at.ScriptPubKey = spk;
			Assert.True(below.IsDust());
			Assert.False(at.IsDust());

			var policy = Main.CreateTransactionBuilder().StandardTransactionPolicy;
			Assert.Equal(Money.Coins(0.001m), policy.MinRelayTxFee.GetFee(1000));
			Assert.Equal(Money.Coins(1_000_000m), policy.MaxTxFee.GetFee(1_000_000));
			Assert.True(policy.MaxTxFee.GetFee(1_000_000) <= Main.Consensus.MaxSupply);
		}

		[Fact]
		public void HandshakeSendsNothingBeforeVerack()
		{
			var caps = Main.Consensus.ConsensusFactory.GetProtocolCapabilities(Luckycoin.ProtocolVersion);
			Assert.False(caps.SupportAddrv2);
			Assert.False(caps.SupportWitness);
		}

		[Fact]
		public void RegisteredInTheExplorer()
		{
			var main = new NBXplorerNetworkProvider(ChainName.Mainnet).GetLKY();
			Assert.NotNull(main);
			Assert.Equal(new KeyPath("0'"), main.CoinType);
			Assert.Same(Main, main.NBitcoinNetwork);
			Assert.Equal(new KeyPath("1'"), new NBXplorerNetworkProvider(ChainName.Regtest).GetLKY().CoinType);
			var xpub = new ExtKey().Neuter().GetWif(Main).ToString();
			Assert.ThrowsAny<Exception>(() => main.DerivationStrategyFactory.Parse(xpub));
			Assert.NotNull(main.DerivationStrategyFactory.Parse(xpub + "-[legacy]"));
			// Both coins registered side by side with shared magics and genesis
			Assert.NotNull(new NBXplorerNetworkProvider(ChainName.Mainnet).GetLTC());
			Assert.NotNull(new NBXplorerNetworkProvider(ChainName.Testnet).GetDOGE());
		}

		static string Hex(uint256 hash) => Convert.ToHexString(hash.ToBytes()).ToLowerInvariant();

		static int IndexOf(byte[] haystack, byte[] needle)
		{
			for (int i = 0; i <= haystack.Length - needle.Length; i++)
				if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
					return i;
			return -1;
		}
	}

	static class Extensions
	{
		public static T Also<T>(this T value, Action<T> action) { action(value); return value; }
	}
}
