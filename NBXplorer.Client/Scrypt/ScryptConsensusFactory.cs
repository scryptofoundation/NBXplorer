using System.Collections.Generic;
using System.Linq;
using NBitcoin;
using NBitcoin.Altcoins;
using NBitcoin.Protocol;

namespace NBXplorer.Scrypt
{
	/// <summary>
	/// Consensus factory for the merge-mined scrypt coins Scrypto Pay adds (Dingocoin first). Blocks and P2P headers
	/// carry an AuxPoW proof after the 80-byte header when bit 8 of the version is set, in Dogecoin's format.
	/// </summary>
	public class ScryptConsensusFactory : ConsensusFactory
	{
		public ScryptConsensusFactory(bool supportWitness, Money dustThreshold, FeeRate minRelayTxFee, FeeRate maxTxFee)
		{
			SupportWitness = supportWitness;
			DustThreshold = dustThreshold;
			MinRelayTxFee = minRelayTxFee;
			MaxTxFee = maxTxFee;
		}

		public bool SupportWitness { get; }
		/// <summary>The coin's own dust rule: outputs below this are not relayed.</summary>
		public Money DustThreshold { get; }
		public FeeRate MinRelayTxFee { get; }
		public FeeRate MaxTxFee { get; }

		public override Payload CreatePayload(string command)
		{
			return command == "headers" ? new AuxPowHeadersPayload(this) : base.CreatePayload(command);
		}

		public override Block CreateBlock()
		{
			return new AuxPowBlock(CreateBlockHeader(), this);
		}

		public override Transaction CreateTransaction()
		{
			return new ScryptTransaction(this);
		}

		public override TxOut CreateTxOut()
		{
			return new ScryptTxOut(this);
		}

		public override ProtocolCapabilities GetProtocolCapabilities(uint protocolVersion)
		{
			var capabilities = base.GetProtocolCapabilities(protocolVersion);
			capabilities.SupportWitness = SupportWitness;
			// These nodes speak protocol 70144 on Bitcoin Core 0.14 code, which knows no BIP155. NBitcoin sends
			// sendaddrv2 before verack from 70016 on, and the node scores any message before verack as misbehaving.
			capabilities.SupportAddrv2 = false;
			return capabilities;
		}

		protected override TransactionBuilder CreateTransactionBuilderCore(Network network)
		{
			var txBuilder = base.CreateTransactionBuilderCore(network);
			txBuilder.StandardTransactionPolicy.MinRelayTxFee = MinRelayTxFee;
			txBuilder.StandardTransactionPolicy.MaxTxFee = MaxTxFee;
			return txBuilder;
		}
	}

#pragma warning disable CS0618 // Type or member is obsolete: the factory is the one that creates these
	public class ScryptTransaction : Transaction
	{
		readonly ConsensusFactory _factory;
		public ScryptTransaction(ConsensusFactory factory) { _factory = factory; }
		public override ConsensusFactory GetConsensusFactory() => _factory;
	}

	public class ScryptTxOut : TxOut
	{
		readonly ScryptConsensusFactory _factory;
		public ScryptTxOut(ScryptConsensusFactory factory) { _factory = factory; }
		public override Money GetDustThreshold() => _factory.DustThreshold;
		public override ConsensusFactory GetConsensusFactory() => _factory;
	}

	public class AuxPowBlock : Block
	{
		public const int VERSION_AUXPOW = 1 << 8;
		readonly ConsensusFactory _factory;

		public AuxPowBlock(BlockHeader header, ConsensusFactory factory) : base(header)
		{
			_factory = factory;
		}

		Dogecoin.AuxPow auxPow = new Dogecoin.AuxPow();
		/// <summary>The merge-mining proof; empty when the header's version has no AuxPoW flag.</summary>
		public Dogecoin.AuxPow AuxPow { get => auxPow; set => auxPow = value; }
		public bool HasAuxPow => (Header.Version & VERSION_AUXPOW) != 0;
		/// <summary>The chain ID in bits 16 and up of the version.</summary>
		public int ChainId => Header.Version >> 16;

		// Block's header and vtx fields are internal to NBitcoin; their public properties are used instead.
		internal void ReadWriteHeader(BitcoinStream stream)
		{
			var h = Header;
			stream.ReadWrite(ref h);
			Header = h;
			if ((h.Version & VERSION_AUXPOW) != 0)
				stream.ReadWrite(ref auxPow);
		}

		public override void ReadWrite(BitcoinStream stream)
		{
			using (stream.ConsensusFactoryScope(_factory))
			{
				ReadWriteHeader(stream);
				var txs = Transactions;
				stream.ReadWrite(ref txs);
				Transactions = txs;
			}
		}

		public override ConsensusFactory GetConsensusFactory() => _factory;
	}

	/// <summary>P2P headers: each header is followed by its AuxPoW (when flagged) and a zero transaction count.</summary>
	public class AuxPowHeadersPayload : HeadersPayload
	{
		readonly ConsensusFactory _factory;
		public AuxPowHeadersPayload(ConsensusFactory factory) { _factory = factory; }

		class HeaderWithTxCount : IBitcoinSerializable
		{
			internal AuxPowBlock Block;
			public HeaderWithTxCount() { }
			internal HeaderWithTxCount(AuxPowBlock block) { Block = block; }

			public void ReadWrite(BitcoinStream stream)
			{
				Block ??= (AuxPowBlock)stream.ConsensusFactory.CreateBlock();
				Block.ReadWriteHeader(stream);
				if (stream.Serializing)
					VarInt.StaticWrite(stream, 0);
				else
					VarInt.StaticRead(stream);
			}
		}

		List<HeaderWithTxCount> headers = new List<HeaderWithTxCount>();

		/// <summary>The blocks (header and AuxPoW, no transactions) of the last message read or set.</summary>
		public IReadOnlyList<AuxPowBlock> Blocks => headers.Select(h => h.Block).ToList();

		public void SetBlocks(IEnumerable<AuxPowBlock> blocks)
		{
			headers = blocks.Select(b => new HeaderWithTxCount(b)).ToList();
			Headers.Clear();
			Headers.AddRange(headers.Select(h => h.Block.Header));
		}

		public override void ReadWriteCore(BitcoinStream stream)
		{
			using (stream.ConsensusFactoryScope(_factory))
			{
				if (stream.Serializing)
				{
					if (headers.Count == Headers.Count && headers.Select(h => h.Block.Header).SequenceEqual(Headers))
						stream.ReadWrite(ref headers);
					else
						base.ReadWriteCore(stream);
					return;
				}
				stream.ReadWrite(ref headers);
				Headers.Clear();
				Headers.AddRange(headers.Select(h => h.Block.Header));
			}
		}
	}
#pragma warning restore CS0618
}
