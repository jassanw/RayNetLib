# Reporting security issues

Please report suspected memory safety, native loading or package integrity issues privately. Use [GitHub private vulnerability reporting](https://github.com/jassanw/RayNetLib/security/advisories/new) if enabled. Otherwise, ask the maintainer for a private contact channel without posting vulnerability details in a public issue.

Include the RayNetLib and RayNetLib.Native versions, operating system, CPU architecture, .NET version and a minimal reproduction with any sensitive data removed. Identify custom builds and the raylib revision. Do not attach credentials, private assets or full process dumps.

Treat untrusted assets as input to native decoders. Validate file origin and size, and isolate processing when your application handles untrusted data.
