#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:property LangVersion=15.0
#:property OutputType=Library
#:property AllowUnsafeBlocks=true
#:property PublishAot=false
#:property PackAsTool=false
#:property IsPackable=true
#:property PackageId=RayNetLib
#:property Version=1.1.0
#:property AssemblyVersion=1.0.0.0
#:property FileVersion=1.1.0.0
#:property Description="C# bindings for raylib with scoped drawing, span-based geometry and System.Numerics vectors."
#:property PackageTags="raylib graphics gamedev game-development audio 2d 3d"
#:property Authors="jassanw"
#:property PackageLicenseExpression=MIT
#:property RepositoryType=git
#:property RepositoryUrl=https://github.com/jassanw/RayNetLib
#:property PackageProjectUrl=https://github.com/jassanw/RayNetLib
#:package RayNetLib.Native@6.0.0-* IncludeAssets=native
#:include src/*.cs
