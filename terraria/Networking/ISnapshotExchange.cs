using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal interface ISnapshotExchange
{
    void Receive(string message);
    string FormatLocal();

    async Task WriteLocalAsync(StreamWriter writer, CancellationToken cancellationToken)
    {
        await writer.WriteLineAsync(FormatLocal().AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
