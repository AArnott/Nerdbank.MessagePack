// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public partial class MessagePackAsyncWriterTests
{
	[Test]
	public void WriteVeryLargeData()
	{
		MessagePackAsyncWriter writer = new(PipeWriter.Create(Stream.Null));
		writer.WriteRaw(new byte[1024 * 1024]);
	}
}
