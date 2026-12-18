# Scrypto Foundation fork

This fork of [NBXplorer](https://github.com/dgarage/NBXplorer) adds the merge-mined Scrypt coins that
Scrypto Pay Server accepts and upstream does not index. Everything else is upstream NBXplorer, unchanged.

## Coins

| Coin | Code | Chain name | Status |
|---|---|---|---|
| Dingocoin | `DINGO` | `dingo` | Defined and tested; indexed a live mainnet node |
| Luckycoin | `LKY` | `lky` | Defined and tested against real mainnet blocks and signatures |
| Bellscoin | `BELLS` | `bells` | Defined and tested against real mainnet blocks |
| Junkcoin | `JKC` | `jkc` | Defined and tested against real mainnet blocks |

Turn a coin on like any upstream chain, with the `chains` setting and the per-chain node settings, for example
`NBXPLORER_CHAINS=dingo`, `NBXPLORER_DINGORPCURL`, `NBXPLORER_DINGONODEENDPOINT`. See the
[configuration reference](configuration-reference.md). Each coin is meant to be switched on separately, once its
node has fully synced.

## What the fork changes

The coin code lives in its own files, so that taking a new upstream release means reapplying a few lines:

* `NBXplorer.Client/Scrypt/`: the coin definitions and the shared code they use.
* `NBXplorer.Client/NBXplorerNetworkProvider.<Coin>.cs`: one file per coin that registers it with the explorer.
* `NBXplorer.Client/NBXplorerNetworkProvider.cs`: one `Init<Coin>` line per coin.
* `NBXplorer.Client/NBXplorerNetwork.cs`, `NBXplorer/Backend/Indexer.cs` and `NBXplorer/Configuration/RPCArgs.cs`:
  a per-chain user agent suffix (Junkcoin) and the start-up chain check below.
* `NBXplorerNetworkProvider.Litecoin.cs` and `.Dogecoin.cs`: the chain check turned on for the two upstream chains
  that share a magic or genesis with the added ones.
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
* **Dust and fee limits per coin.** The dust threshold (flat, or Bitcoin's fee-rate rule at the coin's rate), minimum relay fee and maximum fee come from the coin
  definition. The maximum fee rate is kept low enough that `FeeRate.GetFee` cannot overflow on a large transaction.
* **A signature hash prefix per network.** A coin can hash 32 bytes before Bitcoin's legacy signature preimage.
  Luckycoin needs it; the transaction refuses segwit signature hashes when a prefix is set.
* **Transactions without inputs.** Written without a witness, an empty input list reads like a segwit marker. If
  the witness reading fails, the parser reads the transaction again as one with no inputs (Junkcoin's first HogEx).
* **Witness on or off per coin.** For a coin without segwit, the explorer refuses segwit and taproot derivation
  schemes and only tracks legacy wallets.

### Dingocoin (`Dingocoin.cs`)

* Parameters are taken from Dingocoin Core 1.18 `chainparams.cpp`; the explorer requires node version 1.18.0 or
  newer (`MinRPCVersion`), since older nodes cannot follow the chain past the 1.18 hard fork.
* Mainnet shares Dogecoin's genesis block and address prefixes (`D...` addresses). Block 1 differs, and the
  definition records its hash. The start-up chain check (below) refuses a Dogecoin node by it.
* No segwit. The bech32 prefixes `dingo` and `tdingo` are set only so that Bitcoin `bc1` addresses are not
  accepted as Dingocoin.
* Dust is 1 DINGO; the minimum relay fee is 1 DINGO per kB.
* Maximum supply is set to 10 billion, so amounts above Bitcoin's 21 million pass the PSBT amount bound.
* Wallets use coin type `3'` on mainnet (Dogecoin's; SLIP-44 has no Dingocoin entry) and `1'` on test networks.
* The node's cookie file is looked up in the `Dingocoin` data directory.

### Luckycoin (`Luckycoin.cs`)

* Parameters are taken from Luckycoin Core 5.0.1 `chainparams.cpp`; the explorer requires node version 5.0.1,
  the mandatory release.
* **Signatures commit to a chain id.** From height 276,500 the node hashes `LUCKYCOIN_REVIVAL` (a uint256) before
  every legacy signature preimage. Mainnet is far past that height, so its transactions always sign and verify with
  the prefix. Regtest and the private testnet stay below it and use Bitcoin's hash. The tests check a real mainnet
  signature that verifies only with the prefix, and a PSBT signed on mainnet that fails under Bitcoin's hash.
* **Shared magic.** Mainnet's magic is Litecoin's and testnet's is Dogecoin testnet's, so the handshake cannot tell
  them apart. Wire each chain to its own node.
* **Bitcoin look-alikes.** Luckycoin uses Bitcoin's xpub and P2SH byte, so one xpub string and one `3...` address
  are valid on both chains. P2PKH addresses start with `K` or `L` and are not valid Litecoin addresses.
* Merge-mined (AuxPoW) with chain id `0x2013`. The test blocks around height 176,000 carry the chain id without an AuxPoW proof; later ones carry both.
* No segwit; the bech32 prefixes `lky` and `tlky` only keep `bc1` addresses out.
* Dust is 0.01 LKY (the soft limit); the minimum relay fee is 0.001 LKY per kB.
* Maximum amount is 20 million LKY, the node's per-transaction bound. There is no supply cap.
* Wallets use coin type `0'` on mainnet, as Sparrow-Scrypt does, and `1'` on test networks.

### Junkcoin (`Junkcoin.cs`)

* Parameters are taken from Junkcoin Core 4.0.3.1 (`Junkcoin-Foundation/junkcoin`) `chainparams.cpp`; the
  explorer requires node version 4.0.3, the release required before the segwit height.
* **Litecoin's codebase with Dogecoin's header.** Version 4 is Litecoin Core 0.21.4 with MWEB, plus the AuxPoW
  header (chain id `0x2020`, merge-mined from block 173,004). Segwit, taproot and MWEB are active on mainnet.
* **MWEB.** A peer that does not ask for MWEB gets blocks without MWEB data, as the indexer takes Litecoin's. The
  HogEx at the end of each block is an ordinary transaction then. The first one (block 1,165,000) has no inputs; see
  the shared code above.
* **Peer filter.** Junkcoin nodes drop any peer whose user agent names neither `JKC:3.1.1` nor `JunkcoinCore:4.`.
  The indexer appends ` (JunkcoinCore:4.0 compatible)` to its own `NBXplorer-...` agent for this chain only, so
  it is kept and can still find itself in the node's peer list.
* **Shared magic and ports.** Mainnet's magic is Litecoin's and Luckycoin's; testnet and regtest share one magic and
  one port; P2P and RPC default to the same port (9771), so a node must set one of them; the explorer's default RPC port is 9772, as in the Scrypto node bundle.
* **Bitcoin look-alikes.** Junkcoin uses Bitcoin's xpub and P2SH byte, like Luckycoin: one xpub string and one `3...`
  address are valid on Bitcoin, Luckycoin and Junkcoin. P2PKH addresses start with `7`; bech32 uses `jc`.
* Dust follows Bitcoin's rule at 30 sat/vB (5,460 sat for P2PKH); the minimum relay fee is 1 sat/vB. Signatures use
  Bitcoin's hash.
* Maximum amount is 54 million JKC, the node's per-amount bound. There is no supply cap.
* Wallets use coin type `0'` on mainnet, as Sparrow-Scrypt does, and `1'` on test networks. Testnet and regtest
  take `tpub` keys, as Sparrow-Scrypt does, where the node itself uses Dogecoin's `dgub`.

### Bellscoin (`Bellscoin.cs`)

* Parameters are taken from Bells Core 3.1.1-rc2 (`BellsChain/bellscoin`, commit `55a426dd`)
  `kernel/chainparams.cpp`; the explorer requires node version 3.0.0 (`getnetworkinfo` version 30000), which most
  of mainnet runs.
* **Bitcoin Core 28 with Namecoin's AuxPoW.** Merge-mined from block 144,000 with chain id 16 (`0x2010` with the
  BIP9 bits). The parent chain's coinbase may carry a witness. Segwit is active from 144,000 and taproot script
  rules on every block; wallets are native segwit (`bel1...`).
* **The `D...` collision.** Bellscoin's P2SH byte (30) is Dogecoin's and Dingocoin's P2PKH byte, so a Dogecoin
  address parses as a Bellscoin P2SH that nobody can spend. Applications should refuse base58 P2SH destinations on
  Bellscoin; the coin definition cannot tell the two apart. P2PKH addresses start with `B`.
* **Dogecoin's extended keys.** Mainnet uses `dgub`/`dgpv`, so one extended key string is valid on Dogecoin,
  Dingocoin and Bellscoin. Testnet and regtest take `tpub`, as Sparrow-Scrypt does.
* **Shared genesis and magic.** Mainnet and testnet share the genesis block; block 1 tells them apart. Regtest uses
  Bitcoin's regtest magic and ports with its own genesis, so the chain check refuses a Bitcoin regtest node.
* The code is `BELLS`: the unit is BEL, which exchanges use for Bella Protocol.
* Dust and fees are Bitcoin Core's: 546 sat for P2PKH, 294 for P2WPKH, minimum relay fee 1 sat/vB. Signatures use
  Bitcoin's hash.
* Maximum amount is 92 million BEL, the node's per-amount bound. There is no supply cap.
* Wallets use coin type `762'` on mainnet (SLIP-44, as Sparrow-Scrypt does) and `1'` on test networks. The RPC
  port is 8332 on mainnet in 3.1.1 (version 4 moves it to 19918), so set it explicitly.
* The node's cookie file is looked up in the `Bells` data directory.

### Start-up chain check

Several chains share a magic (Litecoin, Luckycoin and Junkcoin mainnet; Dogecoin, Luckycoin and Junkcoin testnet;
Bitcoin and Bellscoin regtest) or a genesis (Dogecoin and Dingocoin mainnet; Junkcoin mainnet and testnet;
Bellscoin mainnet and testnet). A node of the wrong one completes the P2P handshake, so the indexer checks the node
itself before it indexes. For Litecoin, Dogecoin, Dingocoin, Luckycoin, Junkcoin and Bellscoin
(`CheckChainIdentity`):

* the RPC node's genesis must be the chain's, and its block 1 must match where the genesis is shared;
* the P2P peer must be the RPC node: the RPC node has to list the explorer's own user agent among its peers.

If either fails, the indexer logs why and retries, and indexes nothing. Dingocoin regtest is byte-identical to
Dogecoin regtest, so nothing tells those two apart.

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
