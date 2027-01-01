// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public partial class AssociatedFactoryBox<T>
{
	public T? Value { get; set; }

#pragma warning disable SA1300 // The runtime registry looks up this generated nested type name.
	public class __MessagePackFactory;
#pragma warning restore SA1300
}
