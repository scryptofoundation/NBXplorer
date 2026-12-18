using System.Collections.Generic;
using System.Threading.Tasks;
using NBitcoin;
using Xunit;

namespace NBXplorer.Scrypt.Tests
{
	/// <summary>The start-up check that refuses a node of another chain sharing a magic or a genesis.</summary>
	public class ChainIdentityTests
	{
		// A node as the check sees it: its block count and its hashes at heights 0 and 1 (real block 1 hashes, read
		// from synced nodes on 2026-12-18).
		record FakeNode(string Name, uint256 Genesis, uint256 Block1, long Blocks = 1_000_000)
		{
			public Task<uint256> GetBlockHash(int height) => Task.FromResult(height == 0 ? Genesis : Block1);
		}

		static readonly FakeNode Litecoin = new("LTC main", NBitcoin.Altcoins.Litecoin.Instance.Mainnet.GenesisHash,
			uint256.Parse("80ca095ed10b02e53d769eb6eaf92cd04e9e0759e5be4a8477b42911ba49c78f"));
		static readonly FakeNode Dogecoin = new("DOGE main", NBitcoin.Altcoins.Dogecoin.Instance.Mainnet.GenesisHash,
			uint256.Parse("82bc68038f6034c0596b6e313729793a887fded6e92a31fbdf70863f89d9bea2"));
		static readonly FakeNode Dingocoin = new("DINGO main", Scrypt.Dingocoin.Instance.Mainnet.GenesisHash, Scrypt.Dingocoin.MainnetBlock1);
		static readonly FakeNode Luckycoin = new("LKY main", Scrypt.Luckycoin.Instance.Mainnet.GenesisHash,
			uint256.Parse("cf2f78756f0fa64bc4ce80e6d500661cc4c20f2be28c7d859467dceb0adfa2de"));
		static readonly FakeNode Junkcoin = new("JKC main", Scrypt.Junkcoin.Instance.Mainnet.GenesisHash, Scrypt.Junkcoin.MainnetBlock1);
		static readonly FakeNode JunkcoinTest = new("JKC test", Scrypt.Junkcoin.Instance.Testnet.GenesisHash, Scrypt.Junkcoin.TestnetBlock1);
		static readonly FakeNode Bellscoin = new("BELLS main", Scrypt.Bellscoin.Instance.Mainnet.GenesisHash, Scrypt.Bellscoin.MainnetBlock1);
		// a Bells testnet node: the mainnet genesis and any other block 1
		static readonly FakeNode BellscoinTest = new("BELLS test", Scrypt.Bellscoin.Instance.Testnet.GenesisHash, uint256.One);

		static readonly Dictionary<string, FakeNode> Own = new()
		{
			["LTC"] = Litecoin, ["DOGE"] = Dogecoin, ["DINGO"] = Dingocoin, ["LKY"] = Luckycoin, ["JKC"] = Junkcoin, ["BELLS"] = Bellscoin
		};

		static NBXplorerNetwork Explorer(string code, ChainName chain = null) =>
			new NBXplorerNetworkProvider(chain ?? ChainName.Mainnet).GetFromCryptoCode(code);

		static Task<string> Check(NBXplorerNetwork network, FakeNode node) =>
			network.CheckChainIdentityAsync(node.Blocks, node.GetBlockHash);

		[Theory]
		[InlineData("LTC")]
		[InlineData("DOGE")]
		[InlineData("DINGO")]
		[InlineData("LKY")]
		[InlineData("JKC")]
		[InlineData("BELLS")]
		public async Task AcceptsItsOwnNodeAndRefusesEveryOther(string code)
		{
			var network = Explorer(code);
			Assert.True(network.CheckChainIdentity);
			Assert.Null(await Check(network, Own[code]));
			foreach (var (other, node) in Own)
			{
				if (other == code)
					continue;
				var error = await Check(network, node);
				Assert.NotNull(error);
				Assert.StartsWith(code + ":", error);
			}
		}

		[Fact]
		public async Task SharedGenesisIsToldApartByBlock1()
		{
			// Dingocoin and Dogecoin mainnet: one genesis
			Assert.Equal(Dogecoin.Genesis, Dingocoin.Genesis);
			Assert.Contains("block 1", await Check(Explorer("DINGO"), Dogecoin));
			Assert.Contains("block 1", await Check(Explorer("DOGE"), Dingocoin));
			// Junkcoin mainnet and testnet: one genesis
			Assert.Equal(Junkcoin.Genesis, JunkcoinTest.Genesis);
			Assert.Contains("block 1", await Check(Explorer("JKC"), JunkcoinTest));
			Assert.Contains("block 1", await Check(Explorer("JKC", ChainName.Testnet), Junkcoin));
			Assert.Null(await Check(Explorer("JKC", ChainName.Testnet), JunkcoinTest));
			// Bellscoin mainnet and testnet: one genesis
			Assert.Equal(Bellscoin.Genesis, BellscoinTest.Genesis);
			Assert.Contains("block 1", await Check(Explorer("BELLS"), BellscoinTest));
		}

		[Fact]
		public async Task SharedMagicIsToldApartByGenesis()
		{
			// Litecoin, Luckycoin and Junkcoin mainnet: one magic
			Assert.Equal(Explorer("LTC").NBitcoinNetwork.Magic, Explorer("LKY").NBitcoinNetwork.Magic);
			Assert.Equal(Explorer("LTC").NBitcoinNetwork.Magic, Explorer("JKC").NBitcoinNetwork.Magic);
			Assert.Contains("genesis", await Check(Explorer("LKY"), Litecoin));
			Assert.Contains("genesis", await Check(Explorer("JKC"), Luckycoin));
			Assert.Contains("genesis", await Check(Explorer("LTC"), Junkcoin));
		}

		[Fact]
		public async Task ANodeWithoutBlock1IsCheckedByGenesisOnly()
		{
			// A node that has only its genesis (just started) cannot be asked for block 1.
			var fresh = Dogecoin with { Blocks = 0, Block1 = null };
			Assert.Null(await Check(Explorer("DINGO"), fresh));
			Assert.Null(await Check(Explorer("DOGE"), fresh));
			Assert.NotNull(await Check(Explorer("LKY"), fresh));
		}

		[Fact]
		public void OtherChainsAreNotChecked()
		{
			Assert.False(Explorer("BTC").CheckChainIdentity);
			Assert.Null(Explorer("LKY").Block1Hash);
			Assert.Null(Explorer("DINGO", ChainName.Regtest).Block1Hash);
		}
	}
}
