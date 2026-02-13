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

using System.Collections.Generic;
using System.Xml;
using System.IO;
using System.IO.Abstractions;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CycloneDX.Interfaces;
using CycloneDX.Models;
using System;

namespace CycloneDX.Services
{
    public class PackagesFileService : IPackagesFileService
    {
        private static readonly Regex REGEX = new Regex(@"^net(\d)(\d)(\d)?$");

        private XmlReaderSettings _xmlReaderSettings = new XmlReaderSettings 
        {
            Async = true
        };
        
        private IFileSystem _fileSystem;
        private FileDiscoveryService _fileDiscoveryService;

        public PackagesFileService(IFileSystem fileSystem)
        {
            _fileSystem = fileSystem;
            _fileDiscoveryService = new FileDiscoveryService(fileSystem);
        }

        /// <summary>
        /// Analyzes a single packages.config file for NuGet package references.
        /// </summary>
        /// <param name="packagesFilePath"></param>
        /// <returns></returns>
        public async Task<NugetPackages> GetNugetPackagesAsync(string packagesFilePath)
        {
            var packages = new NugetPackages();
            using (StreamReader fileReader = _fileSystem.File.OpenText(packagesFilePath))
            {
                using (XmlReader reader = XmlReader.Create(fileReader, _xmlReaderSettings))
                {
                    while (await reader.ReadAsync().ConfigureAwait(false))
                    {
                        if (reader.IsStartElement() && reader.Name == "package")
                        {
                            packages.Add(new NugetPackage
                            {
                                Name = reader["id"],
                                Version = reader["version"],
                            }, packagesFilePath, null);

                            var targetFrameworkVersion = reader["targetFramework"];
                            if (targetFrameworkVersion != null)
                            {
                                var match = REGEX.Match(targetFrameworkVersion);
                                var version = match.Success ? $"{match.Groups[1].Value}.{match.Groups[2].Value}{(String.IsNullOrEmpty(match.Groups[3].Value) ? "" : $".{match.Groups[3].Value}")}" : targetFrameworkVersion;

                                packages.AddTargetFramework(version, packagesFilePath);
                            }
                        }
                    }
                }
            }

            packages.PropagateExclude();
            return packages;
        }

        /// <summary>
        /// Recursively searches a directory and analyzes all packages.config files for NuGet package references.
        /// </summary>
        /// <param name="directoryPath"></param>
        /// <returns></returns>
        public async Task<NugetPackages> RecursivelyGetNugetPackagesAsync(string directoryPath)
        {
            var packages = new NugetPackages();
            var packageFiles = _fileDiscoveryService.GetPackagesConfigFiles(directoryPath);

            foreach (var packageFile in packageFiles)
            {
                var newPackages = await GetNugetPackagesAsync(packageFile).ConfigureAwait(false);
                packages.Add(newPackages, null, null);
            }

            packages.PropagateExclude();
            return packages;
        }
    }
}
