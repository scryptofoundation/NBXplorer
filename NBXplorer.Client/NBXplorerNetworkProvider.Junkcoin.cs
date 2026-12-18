using NBitcoin;
using System;

namespace NBXplorer
{
    public partial class NBXplorerNetworkProvider
    {
		private void InitJunkcoin(ChainName networkType)
		{
			Add(new NBXplorerNetwork(Scrypt.Junkcoin.Instance, networkType)
			{
				// getnetworkinfo "version" of v4.0.3, the release required before the segwit height 1,145,000
				MinRPCVersion = 4000300,
				ChainLoadingTimeout = TimeSpan.FromHours(1),
				ChainCacheLoadingTimeout = TimeSpan.FromMinutes(2),
				// The Foundation's wallets and Sparrow-Scrypt use Bitcoin's 0' (drongo Coin.java:46-50); 1' off mainnet
				CoinType = NetworkType == ChainName.Mainnet ? new KeyPath("0'") : new KeyPath("1'"),
				UserAgentSuffix = Scrypt.Junkcoin.UserAgentSuffix,
				// Mainnet shares Litecoin's magic and its own testnet's genesis; block 1 tells main and test apart.
				CheckChainIdentity = true,
				Block1Hash = NetworkType == ChainName.Mainnet ? Scrypt.Junkcoin.MainnetBlock1 : NetworkType == ChainName.Testnet ? Scrypt.Junkcoin.TestnetBlock1 : null
			});
		}

		public NBXplorerNetwork GetJKC()
		{
			return GetFromCryptoCode(Scrypt.Junkcoin.Instance.CryptoCode);
		}
	}
}
