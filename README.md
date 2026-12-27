# MTS3-ASCOM

MTS3-ASCOM is an ASCOM Telescope driver for the MTS-3 telescope controller.

Current release version: **1.2.1**

## Overview

MTS3-ASCOM communicates directly with the MTS-3 controller through its
LX200-compatible serial interface.

The driver is implemented as an ASCOM Local Server and supports the
ASCOM ITelescopeV4 interface.

It is intended for use with modern Windows astronomy applications,
including 64-bit ASCOM clients, while allowing multiple applications
to share the same MTS-3 connection.

This project was originally created for personal use because the legacy
LXP Telescope driver available to the author could not be used with
64-bit N.I.N.A. in the author's environment. MTS3-ASCOM was developed
as a modern ASCOM option for continued use of the MTS-3 controller.
This describes the author's test environment and is not a general
compatibility claim about the LXP driver.

## Requirements

- Windows 10 (tested environment)
- ASCOM Platform 7 (tested with version 7.1.3.4851)
- .NET Framework 4.8
- MTS-3 controller with a compatible RS-232 connection

Version 1.2.1 has been hardware-tested on Windows 10.
Other Windows versions have not been validated.

## Supported features

The following functions are implemented:

- Connect and disconnect
- ASCOM ITelescopeV4 asynchronous Connect and Disconnect
- Multiple simultaneous ASCOM clients
- Right Ascension and Declination readout
- Equatorial GOTO
- Synchronous and asynchronous equatorial slew operations
- TargetRightAscension and TargetDeclination
- Sync
- AbortSlew
- Slewing state reporting
- SiteLatitude
- SiteLongitude
- SiteElevation
- SiderealTime
- EquatorialSystem reporting
- MoveAxis on the primary and secondary axes
- DeviceState

The driver reports:

- `EquatorialSystem = equLocalTopocentric`
- `Tracking = true`

The observing-site latitude, longitude and elevation supplied through
the ASCOM interface are stored in the driver's ASCOM Profile and are
shared by connected clients.

## MoveAxis

MoveAxis is intended for manual centering.

The driver provides one fixed moderate movement rate:

- **0.135 degrees/second**

Only one axis may move at a time.

For safety, the following rules apply:

- A direct direction reversal is not permitted.
- Changing to the other axis while motion is active is not permitted.
- Send `MoveAxis(axis, 0)` to stop the current movement.
- Wait until `Slewing` becomes `False` before starting movement in the
  opposite direction or on the other axis.
- Repeating the same active direction may be treated as a no-op.

GOTO and MoveAxis operations cannot run simultaneously.

The MoveAxis implementation has been tested using the N.I.N.A. manual
telescope controls.

## Guiding

ASCOM PulseGuide is intentionally not implemented.

The MTS-3 requires separate start and stop commands for guide motion,
which would make guide-pulse duration dependent on PC-side timing.

For this reason, MTS3-ASCOM leaves guiding to the mount's ST-4 guide
input.

PHD2 can use MTS3-ASCOM as an Aux Mount when telescope coordinates are
required.

## Meridian handling

MTS3-ASCOM does not perform automatic meridian flips.

The driver also does not automatically change the physical East/West
setting of the MTS-3 controller.

Pier-side handling remains under the control of the user and the MTS-3
controller.

## Diagnostic logging

Diagnostic logging can be enabled from **MTS3-ASCOM Center > Settings > Logging**.

The current **ASCOM log folder** is shown in the same Logging section.
The folder location is obtained from the ASCOM Platform at runtime and is
therefore not hard-coded in MTS3-ASCOM.

## Unsupported features

The following functions are intentionally not implemented:

- PulseGuide
- Park
- Unpark
- Home
- SideOfPier
- DestinationSideOfPier
- Altitude/Azimuth GOTO
- Automatic meridian flip
- Tracking start/stop control
- Tracking-rate changes
- Right Ascension rate adjustment
- Declination rate adjustment
- Arbitrary device commands through `CommandBlind`, `CommandBool` or
  `CommandString`

Unsupported ASCOM methods and properties return the appropriate ASCOM
not-implemented exceptions.

## Motion safety

MTS3-ASCOM deliberately uses conservative motion-control behavior.

The driver monitors telescope coordinates to determine when GOTO and
MoveAxis motion have actually stopped instead of assuming that motion
has ended immediately after a stop command.

An active driver-managed motion is stopped when the final ASCOM client
disconnects before the physical serial connection is closed.

The driver does not automatically change persistent MTS-3 motor,
gearing, direction or controller configuration settings.

## Multi-client operation

MTS3-ASCOM is designed to allow multiple ASCOM applications to use one
physical MTS-3 connection.

The first connected client opens the serial connection.

Additional clients share the existing connection.

When one client disconnects while others remain connected, the serial
connection remains open.

The physical serial connection is closed only when the final client
disconnects.

## Hardware testing

Development has included hardware testing with:

- N.I.N.A.
- Stella Navigator
- PHD2 as an ASCOM Aux Mount
- Multiple simultaneous ASCOM clients

Hardware testing has covered, among other things:

- Equatorial Sync
- Short- and long-distance GOTO
- GOTO completion detection
- AbortSlew
- Final-client disconnect during motion
- Repeated multi-client connect/disconnect cycles
- East-side and West-side mount operation
- MoveAxis in all four manual directions
- MoveAxis stop and direction-change safety
- Large observing-site coordinate changes
- Northern/southern hemisphere latitude changes
- Eastern/western longitude changes
- Shared observing-site values between ASCOM clients
- Persistence and reload of observing-site values

## Development and support

MTS3-ASCOM was developed with extensive assistance from OpenAI's ChatGPT.
ChatGPT was used for design discussions, source-code drafting and review,
test planning, log analysis and documentation.

Hardware operation, safety decisions and acceptance testing were performed
and confirmed by the project author using the actual MTS-3 controller.

The project is provided on an as-is basis. Ongoing maintenance,
compatibility with future versions of Windows, the ASCOM Platform or
client applications, and individual user support are not guaranteed.

## Building from source

The ASCOM telescope project targets .NET Framework 4.8.

Run the core tests with:

```powershell
dotnet test tests\MTS3.Core.Tests\MTS3.Core.Tests.csproj
```

Build the complete solution from a Visual Studio Developer PowerShell:

```powershell
msbuild MTS3-ASCOM.slnx /t:Build /p:Configuration=Debug
```

Using `dotnet build` for the complete solution is not recommended because
the .NET Framework ASCOM project contains legacy resource handling that
is intended to be built with Visual Studio MSBuild.

## License

MTS3-ASCOM is distributed under the MIT License.
See LICENSE for details.

MTS3-ASCOM uses the ASCOM Platform and was developed using the ASCOM
.NET Local Server driver template infrastructure. The ASCOM Platform is
maintained by the ASCOM Initiative and is a separate prerequisite for
this project; ASCOM Platform assemblies are not distributed as part of
MTS3-ASCOM.

Third-party components and upstream material, where applicable, remain
subject to their respective license terms.

## Project status

Version 1.2.1 has passed hardware testing and is ready for its first public release.
