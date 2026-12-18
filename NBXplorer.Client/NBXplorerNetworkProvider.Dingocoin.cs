using NBitcoin;
using System;

namespace NBXplorer
{
    public partial class NBXplorerNetworkProvider
    {
		private void InitDingocoin(ChainName networkType)
		{
			Add(new NBXplorerNetwork(Scrypt.Dingocoin.Instance, networkType)
			{
				// getnetworkinfo "version" of v1.18.0.0; older nodes cannot follow the chain past the 1.18 hard fork
				MinRPCVersion = 1180000,
				ChainLoadingTimeout = TimeSpan.FromHours(1),
				ChainCacheLoadingTimeout = TimeSpan.FromMinutes(2),
				// SLIP-44 has no Dingocoin entry; wallets use Dogecoin's 3 (Komodo m/44'/3', drongo Coin.java:45)
				CoinType = NetworkType == ChainName.Mainnet ? new KeyPath("3'") : new KeyPath("1'"),
				// Mainnet shares Dogecoin's genesis; block 1 differs. Regtest is byte-identical to Dogecoin's: nothing tells them apart.
				CheckChainIdentity = true,
				Block1Hash = NetworkType == ChainName.Mainnet ? Scrypt.Dingocoin.MainnetBlock1 : null
			});
		}

		public NBXplorerNetwork GetDINGO()
		{
			return GetFromCryptoCode(Scrypt.Dingocoin.Instance.CryptoCode);
		}
	}
}
