using NBitcoin;
using System;

namespace NBXplorer
{
    public partial class NBXplorerNetworkProvider
    {
		private void InitBellscoin(ChainName networkType)
		{
			Add(new NBXplorerNetwork(Scrypt.Bellscoin.Instance, networkType)
			{
				// getnetworkinfo "version" is 30000 for 3.0.0 (most of mainnet) and 30101 for 3.1.1, far below Bitcoin's
				MinRPCVersion = 30000,
				ChainLoadingTimeout = TimeSpan.FromHours(1),
				ChainCacheLoadingTimeout = TimeSpan.FromMinutes(2),
				// SLIP-0044 762, as drongo (Coin.java:37); 1' off mainnet
				CoinType = NetworkType == ChainName.Mainnet ? new KeyPath("762'") : new KeyPath("1'"),
				// Mainnet shares its genesis with testnet, and regtest its magic with Bitcoin's, Dogecoin's and
				// Dingocoin's regtest; block 1 tells mainnet from testnet.
				CheckChainIdentity = true,
				Block1Hash = NetworkType == ChainName.Mainnet ? Scrypt.Bellscoin.MainnetBlock1 : null
			});
		}

		public NBXplorerNetwork GetBELLS()
		{
			return GetFromCryptoCode(Scrypt.Bellscoin.Instance.CryptoCode);
		}
	}
}
