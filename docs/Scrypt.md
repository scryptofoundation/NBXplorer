# Scrypto Foundation fork

This fork of [NBXplorer](https://github.com/dgarage/NBXplorer) adds the merge-mined Scrypt coins that
Scrypto Pay Server accepts and upstream does not index. Everything else is upstream NBXplorer, unchanged.

## Coins

| Coin | Code | Chain name | Status |
|---|---|---|---|
| Dingocoin | `DINGO` | `dingo` | Defined and tested; indexed a live mainnet node |
| Luckycoin | | | Planned |
| Bellscoin | | | Planned |
| Junkcoin | | | Planned |

The codes and chain names of the planned coins are set when their definitions land.

Turn a coin on like any upstream chain, with the `chains` setting and the per-chain node settings, for example
`NBXPLORER_CHAINS=dingo`, `NBXPLORER_DINGORPCURL`, `NBXPLORER_DINGONODEENDPOINT`. See the
[configuration reference](configuration-reference.md). Each coin is meant to be switched on separately, once its
node has fully synced.

## What the fork changes

The coin code lives in its own files, so that taking a new upstream release means reapplying a few lines:

* `NBXplorer.Client/Scrypt/`: the coin definitions and the shared code they use.
* `NBXplorer.Client/NBXplorerNetworkProvider.<Coin>.cs`: one file per coin that registers it with the explorer.
* `NBXplorer.Client/NBXplorerNetworkProvider.cs`: one `Init<Coin>` line per coin.
* `NBXplorer.Scrypt.Tests/`: fast tests for the coins, with real mainnet blocks as fixtures.
* `NBXplorer.sln`, `docs/configuration-reference.md` and this page.

### Shared code (`ScryptConsensusFactory.cs`)

All four coins are merge-mined (AuxPoW) Dogecoin-family chains. The shared consensus factory handles:

* **AuxPoW blocks and headers.** A block whose version has bit 8 set carries an AuxPoW proof after its header, and
  the `headers` message carries that proof for every header. `AuxPowBlock` and `AuxPowHeadersPayload` read and write
  both, byte for byte.
* **No `sendaddrv2`.** From protocol 70016 NBitcoin sends `sendaddrv2` before `verack`. Nodes built on Bitcoin Core
  0.14 count that as misbehaviour on every connection, and enough reconnects get the explorer banned, so the factory
  turns addrv2 off.
* **Dust and fee limits per coin.** The dust threshold, minimum relay fee and maximum fee come from the coin
  definition. The maximum fee rate is kept low enough that `FeeRate.GetFee` cannot overflow on a large transaction.
* **Witness on or off per coin.** For a coin without segwit, the explorer refuses segwit and taproot derivation
  schemes and only tracks legacy wallets.

### Dingocoin (`Dingocoin.cs`)

* Parameters are taken from Dingocoin Core 1.18 `chainparams.cpp`; the explorer requires node version 1.18.0 or
  newer (`MinRPCVersion`), since older nodes cannot follow the chain past the 1.18 hard fork.
* Mainnet shares Dogecoin's genesis block and address prefixes (`D...` addresses). Block 1 differs, and the
  definition records its hash. A start-up check that the node serves that block is still to come.
* No segwit. The bech32 prefixes `dingo` and `tdingo` are set only so that Bitcoin `bc1` addresses are not
  accepted as Dingocoin.
* Dust is 1 DINGO; the minimum relay fee is 1 DINGO per kB.
* Maximum supply is set to 10 billion, so amounts above Bitcoin's 21 million pass the PSBT amount bound.
* Wallets use coin type `3'` on mainnet (Dogecoin's; SLIP-44 has no Dingocoin entry) and `1'` on test networks.
* The node's cookie file is looked up in the `Dingocoin` data directory.

## Build and test

The fast tests need no node and no database:

```
dotnet test NBXplorer.Scrypt.Tests
```

They check each coin's parameters against its `chainparams.cpp`, parse real mainnet blocks from each era of the
chain (before and after AuxPoW) and write them back byte for byte, check the handshake sends
nothing before `verack`, and check dust, fee and amount limits.

Upstream's own suites (`NBXplorer.Tests`) are unchanged. `DocumentationTests` checks that
`docs/configuration-reference.md` is current; regenerate it with `UPDATE_CONFIGURATION_REFERENCE=1` after adding a
coin.

The Docker image builds from the upstream `Dockerfile`:

```
docker build -t nbxplorer:scrypt .
```

## Adding the next coin

1. Copy `Scrypt/Dingocoin.cs` and fill it from the coin's `chainparams.cpp`: magic bytes, ports, address and key
   prefixes, genesis block, consensus values, dust and fees.
2. Add `NBXplorerNetworkProvider.<Coin>.cs` and its `Init<Coin>` line.
3. Pull real blocks from a synced node (one per consensus era) into `NBXplorer.Scrypt.Tests/Data` and add the tests.
4. Regenerate the configuration reference, run the tests, and run the image against a synced node before turning the
   coin on anywhere.

## Branches and upstream

* `scrypt` is the fork's branch; `master` tracks upstream.
* The fork starts from upstream v2.6.27 (NBXplorer.Client 5.0.14, NBitcoin 10.0.26).
* Upstream tags are not pushed to this fork.
