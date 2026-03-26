// This file is part of CycloneDX Tool for .NET
//
// Licensed under the Apache License, Version 2.0 (the “License”);
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an “AS IS” BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
//
// SPDX-License-Identifier: Apache-2.0
// Copyright (c) OWASP Foundation. All Rights Reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NuGet.Packaging;

namespace CycloneDX.Models
{
    public class NugetPackages
    {
        protected Dictionary<NugetPackage, NugetPackageUsage> Packages { get; set; } = new Dictionary<NugetPackage, NugetPackageUsage>(); //key: package ~ value: package usage

        protected Dictionary<string, NugetPackageUsage> TargetFrameworks { get; set; } = new Dictionary<string, NugetPackageUsage>(); //key: framework version ~ value: packahge usage

        public NugetPackages()
        {
        }

        public NugetPackages(List<NugetPackage> packages)
        {
            foreach (var package in packages)
            {
                Add(package, null, null);
            }
        }

        protected void Allocate(NugetPackage other)
        {
            if (!Packages.ContainsKey(other)) Packages[other] = new NugetPackageUsage();
            else Merge(Packages.Keys.FirstOrDefault(k => k.Equals(other)), other);
        }

        public NugetPackage Merge(NugetPackage previous, NugetPackage other)
        {
            // Ensure packages which were discovered later are reflected as direct references
            if (other.IsDirectReference) previous.IsDirectReference = true;
            // Ensure that packages which are not always dev dependencies are marked non-dev
            if (!other.IsDevDependency) previous.IsDevDependency = false;

            // Merge the dependencies
            if (other.Dependencies != null)
            {
                if (previous.Dependencies == null) previous.Dependencies = other.Dependencies;
                else
                {
                    foreach (var name in other.Dependencies.Keys)
                    {
                        if (!previous.Dependencies.ContainsKey(name)) previous.Dependencies[name] = new HashSet<string>();
                        previous.Dependencies[name].UnionWith(other.Dependencies[name]);
                    }
                }
            }

            return previous;
        }

        public void Add(NugetPackage package, string sourceFile, ISet<string> hints)
        {
            Allocate(package);
            if (sourceFile != null) Packages[package].Add(sourceFile, hints);
        }

        public bool IsEmpty
        {
            get
            {
                return !Packages.Any();
            }
        }

        public ICollection<string> PackageSources(NugetPackage package)
        {
            return Packages[package].SourceHints.Keys;
        }

        public NugetPackageUsage PackageUsage(NugetPackage package)
        {
            return Packages[package];
        }

        public ICollection<NugetPackage> PackageCollection
        {
            get
            {
                return new List<NugetPackage>(Packages.Keys);
            }
        }

        public ICollection<string> TargetFrameworksCollection
        {
            get
            {
                return TargetFrameworks.Keys;
            }
        }

        public void Add(NugetPackages packages, string sourceFile, ISet<string> hints)
        {
            if (hints == null) hints = new HashSet<string>();
            foreach (var other in packages.Packages.Keys)
            {
                Allocate(other);
                Packages[other].UnionWith(packages.Packages[other]);
                if (sourceFile != null) Packages[other].Add(sourceFile, hints);
            }

            foreach (var other in packages.TargetFrameworks.Keys)
            {
                if (!TargetFrameworks.ContainsKey(other)) TargetFrameworks[other] = new NugetPackageUsage();
                TargetFrameworks[other].UnionWith(packages.TargetFrameworks[other]);
                if (sourceFile != null) TargetFrameworks[other].Add(sourceFile, hints);
            }
        }


        public void AddTargetFrameworks(HashSet<string> targetFrameworks, string sourceFile)
        {
            foreach (var targetFrameworkVersion in targetFrameworks) AddTargetFramework(targetFrameworkVersion, sourceFile);
        }

        public void AddTargetFramework(string targetFrameworkVersion, string sourceFile)
        {
            if (!TargetFrameworks.ContainsKey(targetFrameworkVersion)) TargetFrameworks[targetFrameworkVersion] = new NugetPackageUsage();
            if (sourceFile != null) TargetFrameworks[targetFrameworkVersion].Add(sourceFile, new HashSet<string>());
        }

        public void PropagateExclude()
        {
            // Create the lookup
            var packagesLookup = new Dictionary<(string, string), ReversePackage>();
            var queue = new Queue<ReversePackage>();
            foreach (var package in Packages.Keys)
            {
                var reversePackage = new ReversePackage();
                reversePackage.Package = package;
                reversePackage.Parents = new List<ReversePackage>();
                packagesLookup[(package.Name.ToLower(CultureInfo.InvariantCulture), (package.Version.ToLower(CultureInfo.InvariantCulture)))] = reversePackage;
                if (package.Scope == Component.ComponentScope.Excluded) queue.Enqueue(reversePackage);
            }

            // Populate the tree
            foreach (var package in Packages.Keys)
            {
                var parent = packagesLookup[(package.Name.ToLower(CultureInfo.InvariantCulture), (package.Version.ToLower(CultureInfo.InvariantCulture)))];
                if (package.Dependencies != null)
                {
                    foreach (var dependency in package.Dependencies.Keys)
                    {
                        foreach (var version in package.Dependencies[dependency])
                        {
                            var child = packagesLookup[(dependency.ToLower(CultureInfo.InvariantCulture), (version.ToLower(CultureInfo.InvariantCulture)))];
                            child.Parents.Add(parent);
                            child.HadParents = true;
                        }
                    }
                }
            }

            // Propagate excludes
            while (queue.Count > 0)
            {
                var reverse = queue.Dequeue();
                foreach (var dependency in reverse.Package.Dependencies.Keys)
                {
                    foreach (var version in reverse.Package.Dependencies[dependency])
                    {
                        var child = packagesLookup[(dependency.ToLower(CultureInfo.InvariantCulture), (version.ToLower(CultureInfo.InvariantCulture)))];
                        child.Parents.Remove(reverse);
                        if (child.Parents.Count <= 0)
                        {
                            child.Package.Scope = Component.ComponentScope.Excluded;
                            queue.Enqueue(child);
                        }
                    }
                }
            }
        }

        public class ReversePackage
        {
            public NugetPackage Package { get; set; }
            public List<ReversePackage> Parents { get; set; }
            public bool HadParents { get; set; }
        }
    }
}
