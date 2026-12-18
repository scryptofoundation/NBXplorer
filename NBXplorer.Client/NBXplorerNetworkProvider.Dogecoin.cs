using NBitcoin;
using System;

namespace NBXplorer
{
    public partial class NBXplorerNetworkProvider
    {
		private void InitDogecoin(ChainName networkType)
		{
			Add(new NBXplorerNetwork(NBitcoin.Altcoins.Dogecoin.Instance, networkType)
			{
				MinRPCVersion = 140200,
				ChainLoadingTimeout = TimeSpan.FromHours(1),
				ChainCacheLoadingTimeout = TimeSpan.FromMinutes(2),
				CoinType = NetworkType == ChainName.Mainnet ? new KeyPath("3'") : new KeyPath("1'"),
				// Scrypto fork: Dingocoin mainnet shares this genesis, Luckycoin and Junkcoin testnet this testnet magic.
				CheckChainIdentity = true,
				Block1Hash = NetworkType == ChainName.Mainnet ? uint256.Parse("82bc68038f6034c0596b6e313729793a887fded6e92a31fbdf70863f89d9bea2") : null
			});
		}

		public NBXplorerNetwork GetDOGE()
		{
			return GetFromCryptoCode(NBitcoin.Altcoins.Dogecoin.Instance.CryptoCode);
		}
	}
}
