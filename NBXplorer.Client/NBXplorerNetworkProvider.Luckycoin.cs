using NBitcoin;
using System;

namespace NBXplorer
{
    public partial class NBXplorerNetworkProvider
    {
		private void InitLuckycoin(ChainName networkType)
		{
			Add(new NBXplorerNetwork(Scrypt.Luckycoin.Instance, networkType)
			{
				// getnetworkinfo "version" of v5.0.1, the mandatory release with the 720,000 checkpoint
				MinRPCVersion = 5000100,
				ChainLoadingTimeout = TimeSpan.FromHours(1),
				ChainCacheLoadingTimeout = TimeSpan.FromMinutes(2),
				// SLIP-44 lists 743 and 790, but wallets use Bitcoin's 0' (drongo Coin.java:34); 1' off mainnet
				CoinType = NetworkType == ChainName.Mainnet ? new KeyPath("0'") : new KeyPath("1'"),
				// Mainnet shares Litecoin's magic, testnet Dogecoin testnet's; the genesis tells them apart.
				CheckChainIdentity = true
			});
		}

		public NBXplorerNetwork GetLKY()
		{
			return GetFromCryptoCode(Scrypt.Luckycoin.Instance.CryptoCode);
		}
	}
}
