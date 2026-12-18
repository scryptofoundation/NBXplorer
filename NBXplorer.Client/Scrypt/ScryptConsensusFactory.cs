using System.Collections.Generic;
using System.Linq;
using NBitcoin;
using NBitcoin.Altcoins;
using NBitcoin.Crypto;
using NBitcoin.Protocol;

namespace NBXplorer.Scrypt
{
	/// <summary>
	/// Consensus factory for the merge-mined scrypt coins Scrypto Pay adds (Dingocoin first). Blocks and P2P headers
	/// carry an AuxPoW proof after the 80-byte header when bit 8 of the version is set, in Dogecoin's format.
	/// </summary>
	public class ScryptConsensusFactory : ConsensusFactory
	{
		public ScryptConsensusFactory(bool supportWitness, Money dustThreshold, FeeRate minRelayTxFee, FeeRate maxTxFee,
			byte[] signatureHashPrefix = null, FeeRate dustRelayFee = null)
		{
			if (signatureHashPrefix is not null && signatureHashPrefix.Length != 32)
				throw new System.ArgumentException("The signature hash prefix is a serialized uint256", nameof(signatureHashPrefix));
			SupportWitness = supportWitness;
			DustThreshold = dustThreshold;
			MinRelayTxFee = minRelayTxFee;
			MaxTxFee = maxTxFee;
			SignatureHashPrefix = signatureHashPrefix;
			DustRelayFee = dustRelayFee;
		}

		public bool SupportWitness { get; }
		/// <summary>
		/// 32 bytes hashed before the legacy signature preimage (Luckycoin's chain id), or null for Bitcoin's hash.
		/// </summary>
		public byte[] SignatureHashPrefix { get; }
		/// <summary>The coin's own flat dust rule: outputs below this are not relayed. Unused when <see cref="DustRelayFee"/> is set.</summary>
		public Money DustThreshold { get; }
		/// <summary>Bitcoin's dust rule at this fee rate instead of a flat threshold (DUST_RELAY_TX_FEE), or null.</summary>
		public FeeRate DustRelayFee { get; }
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
		readonly ScryptConsensusFactory _factory;
		public ScryptTransaction(ScryptConsensusFactory factory) { _factory = factory; }
		public override ConsensusFactory GetConsensusFactory() => _factory;

		// A transaction with no inputs and no witness (Junkcoin's first HogEx, at the MWEB height, sent without MWEB
		// data) starts with an empty input list, which reads like a segwit marker. Read it as the witness form first,
		// as the node's own parser does; if that fails, read it again as a plain transaction with no inputs.
		public override void ReadWrite(BitcoinStream stream)
		{
			if (stream.Serializing)
			{
				if (Inputs.Count == 0 && Outputs.Count > 0)
				{
					WriteWithoutInputs(stream);
					return;
				}
				base.ReadWrite(stream);
				return;
			}
			if (!_factory.SupportWitness || !stream.Inner.CanSeek)
			{
				base.ReadWrite(stream);
				return;
			}
			var start = stream.Inner.Position;
			try
			{
				base.ReadWrite(stream);
				return;
			}
			catch (System.FormatException)
			{
				stream.Inner.Position = start;
				Inputs.Clear();
				Outputs.Clear();
				ReadWithoutInputs(stream);
			}
		}

		void ReadWithoutInputs(BitcoinStream stream)
		{
			uint version = 0;
			stream.ReadWrite(ref version);
			if (VarInt.StaticRead(stream) != 0)
				throw new System.FormatException("Not a transaction without inputs");
			var count = VarInt.StaticRead(stream);
			if (count == 0)
				throw new System.FormatException("A transaction without inputs must have outputs");
			for (ulong i = 0; i < count; i++)
			{
				var output = _factory.CreateTxOut();
				output.ReadWrite(stream);
				Outputs.Add(output);
			}
			uint lockTime = 0;
			stream.ReadWrite(ref lockTime);
			Version = version;
			LockTime = new LockTime(lockTime);
		}

		void WriteWithoutInputs(BitcoinStream stream)
		{
			var version = Version;
			stream.ReadWrite(ref version);
			VarInt.StaticWrite(stream, 0);
			VarInt.StaticWrite(stream, (ulong)Outputs.Count);
			foreach (var output in Outputs)
				output.ReadWrite(stream);
			uint lockTime = LockTime;
			stream.ReadWrite(ref lockTime);
		}

		// NBitcoin builds the legacy preimage in exactly one stream from this hook (Transaction.GetSignatureHash,
		// HashVersion.Original), so writing the prefix first gives SHA256d(prefix || preimage), the node's rule.
		protected override HashStreamBase CreateSignatureHashStream(HashVersion hashVersion)
		{
			var stream = base.CreateSignatureHashStream(hashVersion);
			if (_factory.SignatureHashPrefix is byte[] prefix && hashVersion == HashVersion.Original)
				stream.Write(prefix, 0, prefix.Length);
			return stream;
		}

		public override uint256 GetSignatureHash(Script scriptCode, int nIn, SigHash nHashType, TxOut spentOutput,
			HashVersion sigversion, PrecomputedTransactionData precomputedTransactionData)
		{
			// The node prefixes the BIP143 preimage too, which the hook above does not cover; refuse rather than sign
			// wrongly. Luckycoin, the one prefixed chain, has no segwit.
			if (_factory.SignatureHashPrefix is not null && sigversion != HashVersion.Original)
				throw new System.NotSupportedException("This chain prefixes legacy signature hashes and has no segwit");
			return base.GetSignatureHash(scriptCode, nIn, nHashType, spentOutput, sigversion, precomputedTransactionData);
		}
	}

	public class ScryptTxOut : TxOut
	{
		readonly ScryptConsensusFactory _factory;
		public ScryptTxOut(ScryptConsensusFactory factory) { _factory = factory; }
		public override Money GetDustThreshold()
		{
			if (_factory.DustRelayFee is not FeeRate fee)
				return _factory.DustThreshold;
			// Bitcoin's GetDustThreshold (policy.cpp) at the coin's own rate: the output plus the input that spends it.
			int inputSize = 32 + 4 + 1 + 4 + (ScriptPubKey.IsScriptType(ScriptType.Witness) ? 107 / 4 : 107);
			return fee.GetFee(inputSize + this.GetSerializedSize());
		}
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
