using NBitcoin;
using NBXplorer.DerivationStrategy;
using Newtonsoft.Json;
using System;

namespace NBXplorer
{
	public class NBXplorerNetwork
	{
		internal NBXplorerNetwork(INetworkSet networkSet, ChainName networkType)
		{
			NBitcoinNetwork = networkSet.GetNetwork(networkType);
			CryptoCode = networkSet.CryptoCode;
			DefaultSettings = NBXplorerDefaultSettings.GetDefaultSettings(networkType);
		}
		public static uint256 UnknownTxId = uint256.Parse("ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff");
		public static string UnknownAssetId = uint256.Parse("ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff").ToString();
		public static AssetMoney UnknownAssetMoney = new AssetMoney(uint256.Parse("ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff"), 1);
		public bool IsElement => NBitcoinNetwork.NetworkSet == NBitcoin.Altcoins.Liquid.Instance;
		public Network NBitcoinNetwork
		{
			get;
			private set;
		}
		
		public int MinRPCVersion
		{
			get;
			internal set;
		}
		public string CryptoCode
		{
			get;
			private set;
		}
		public NBXplorerDefaultSettings DefaultSettings
		{
			get;
			private set;
		}

		internal virtual DerivationStrategyFactory CreateStrategyFactory()
		{
			return new DerivationStrategy.DerivationStrategyFactory(NBitcoinNetwork);
		}

		public DerivationStrategy.DerivationStrategyFactory DerivationStrategyFactory
		{
			get;
			internal set;
		}

		[Obsolete]
		public virtual BitcoinAddress CreateAddress(DerivationStrategyBase derivationStrategy, KeyPath keyPath, Script scriptPubKey)
		{
			return scriptPubKey.GetDestinationAddress(NBitcoinNetwork);
		}

		public bool SupportCookieAuthentication
		{
			get;
			internal set;
		} = true;


		private Serializer _Serializer;
		public Serializer Serializer
		{
			get
			{
				_Serializer ??= new Serializer(this);
				return _Serializer;
			}
		}


		public JsonSerializerSettings JsonSerializerSettings
		{
			get
			{
				return Serializer.Settings;
			}
		}

		

		public TimeSpan ChainLoadingTimeout
		{
			get;
			set;
		} = TimeSpan.FromMinutes(15);

		public TimeSpan ChainCacheLoadingTimeout
		{
			get;
			set;
		} = TimeSpan.FromSeconds(30);

		/// <summary>
		/// Minimum blocks to keep if pruning is activated
		/// </summary>
		public int MinBlocksToKeep
		{
			get; set;
		} = 288;
		public KeyPath CoinType { get; internal set; }

		/// <summary>
		/// Text appended to the P2P user agent, for nodes that drop peers whose user agent does not name their
		/// software (Junkcoin). The agent keeps its unique "NBXplorer-..." start, by which the indexer finds itself
		/// in the node's peer list.
		/// </summary>
		public string UserAgentSuffix { get; internal set; }

		/// <summary>
		/// When true, the indexer refuses a node that is not on this chain: the node's genesis must be this network's,
		/// and its block 1 must be <see cref="Block1Hash"/> when that is known. Also, the P2P peer must be the RPC node.
		/// For chains whose magic or genesis another chain shares, where the handshake proves nothing.
		/// </summary>
		public bool CheckChainIdentity { get; internal set; }

		/// <summary>Block 1 of this chain, where its genesis is shared with another chain; null when not known.</summary>
		public uint256 Block1Hash { get; internal set; }

		/// <summary>
		/// Checks that a node is on this chain, from its block count and its block hash at a height. Returns null when
		/// it is, or the reason it is not. Only blocks 0 and 1 are asked for.
		/// </summary>
		public async System.Threading.Tasks.Task<string> CheckChainIdentityAsync(long nodeBlocks,
			Func<int, System.Threading.Tasks.Task<uint256>> getBlockHash)
		{
			var genesis = await getBlockHash(0);
			if (genesis != NBitcoinNetwork.GenesisHash)
				return $"{CryptoCode}: the node's genesis block is {genesis}, not {NBitcoinNetwork.GenesisHash}: it is a node of another chain";
			if (Block1Hash is null || nodeBlocks < 1)
				return null;
			var block1 = await getBlockHash(1);
			if (block1 != Block1Hash)
				return $"{CryptoCode}: the node's block 1 is {block1}, not {Block1Hash}: it is a node of another chain that shares this genesis";
			return null;
		}

		public override string ToString()
		{
			return CryptoCode.ToString();
		}
		
		public virtual ExplorerClient CreateExplorerClient(Uri uri)
		{
			return new ExplorerClient(this, uri);
		}
	}
}
