// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

if (args is ["touch"])
{
	return TouchDriver.Run();
}

if (args is ["shape"])
{
	return ShapeDriver.Run();
}

if (args is ["serialize"])
{
	return SerializeDriver.Run();
}

return 1;
