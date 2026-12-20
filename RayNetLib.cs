#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:property LangVersion=15.0
#:property OutputType=Library
#:property AllowUnsafeBlocks=true
#:property PublishAot=false
#:property PackAsTool=false
#:property IsPackable=true
#:property PackageId=RayNetLib
#:property Version=0.1.0-alpha.4
#:property Description="C# bindings for raylib with scoped drawing, span-based geometry and System.Numerics vectors."
#:property PackageTags="raylib graphics gamedev"
#:package RayNetLib.Native@6.0.0-* IncludeAssets=native
#:include src/*.cs
