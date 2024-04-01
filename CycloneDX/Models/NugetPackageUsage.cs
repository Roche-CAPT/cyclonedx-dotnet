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
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace CycloneDX.Models
{
    [SuppressMessage("Microsoft.Design", "CA1036:OverrideMethodsOnComparableTypes")]
    public class NugetPackageUsage
    {
        public Dictionary<string, ISet<string>> SourceHints { get; set; } = new Dictionary<string, ISet<string>>(); //key: source file ~ value: hint paths

        public void UnionWith(NugetPackageUsage other)
        {
            foreach (var entry in other.SourceHints)
            {
                Add(entry.Key, entry.Value);
            }
        }

        public void Add(string sourceFile, ISet<string> hints)
        {
            if (hints == null) hints = new HashSet<string>();
            if (SourceHints.ContainsKey(sourceFile)) SourceHints[sourceFile] = SourceHints[sourceFile].Union(hints).ToHashSet();
            else SourceHints[sourceFile] = hints;
        }
    }
}
