using LotSizingDataModel.Instance.Common;
using LotSizingDataModel.Instance.Descriptors.Network;

namespace LotSizingDataModel.Instance.Notation;

/// <summary>
/// Parses and canonicalizes the selected universal notation scheme.
/// </summary>
public sealed class UniversalNotationParser
{
    public UniversalLotSizingNotation Parse(
        string text,
        string? schemeVersion = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormatException(
                "Universal notation cannot be empty.");
        }

        string version =
            schemeVersion ??
            UniversalNotationScheme.CurrentVersion;

        if (!UniversalNotationScheme.IsSupported(version))
        {
            throw new NotSupportedException(
                $"Universal notation scheme version '{version}' " +
                "is not supported.");
        }

        string[] sections =
            text.Split(
                '|',
                StringSplitOptions.TrimEntries);

        if (sections.Length != 3)
        {
            throw new FormatException(
                "Universal notation must contain exactly three " +
                "alpha | beta | gamma sections.");
        }

        return new UniversalLotSizingNotation(
            ParseAlpha(sections[0]),
            version == UniversalNotationScheme.StructuredVersion
                ? ParseStructuredBeta(sections[1])
                : ParseBeta(sections[1], version),
            ParseGamma(sections[2]),
            version);
    }

    public string Canonicalize(
        string text,
        string? schemeVersion = null)
    {
        return Parse(text, schemeVersion).Render();
    }

    private static UniversalNotationAlpha ParseAlpha(
        string section)
    {
        string[] tokens =
            section.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries);

        UniversalItemCardinality cardinality =
            UniversalItemCardinality.Unknown;

        UniversalProblemLevel level =
            UniversalProblemLevel.Unknown;

        ProductStructureType productStructureType =
            ProductStructureType.Unknown;

        UniversalNetworkNotation? network = null;

        foreach (string token in tokens)
        {
            if (token == "1")
            {
                cardinality =
                    UniversalItemCardinality.Single;
            }
            else if (
                token.Equals(
                    "m",
                    StringComparison.OrdinalIgnoreCase))
            {
                cardinality =
                    UniversalItemCardinality.Multiple;
            }
            else if (token == "?")
            {
                cardinality =
                    UniversalItemCardinality.Unknown;
            }
            else if (
                token.Equals(
                    "SL",
                    StringComparison.OrdinalIgnoreCase))
            {
                level =
                    UniversalProblemLevel.SingleLevel;

                productStructureType =
                    ProductStructureType.IndependentItems;
            }
            else if (
                token.StartsWith(
                    "ML:",
                    StringComparison.OrdinalIgnoreCase))
            {
                level =
                    UniversalProblemLevel.MultiLevel;

                productStructureType =
                    UniversalNotationTokenCatalog
                        .ParseProductStructureCode(
                            token[3..]);
            }
            else if (
                token.Equals(
                    "Level:?",
                    StringComparison.OrdinalIgnoreCase))
            {
                level =
                    UniversalProblemLevel.Unknown;
            }
            else if (
                token.StartsWith(
                    "Net:",
                    StringComparison.OrdinalIgnoreCase))
            {
                if (network is not null)
                {
                    throw new FormatException(
                        "Alpha section contains more than one network token.");
                }

                network = ParseNetwork(token);
            }
            else
            {
                throw new FormatException(
                    $"Unknown alpha token '{token}'.");
            }
        }

        if (network is null)
        {
            throw new FormatException(
                "Alpha section must contain a network token.");
        }

        return new UniversalNotationAlpha
        {
            ItemCardinality = cardinality,
            ProblemLevel = level,
            ProductStructureType = productStructureType,
            Network = network
        };
    }

    private static UniversalNetworkNotation ParseNetwork(
        string token)
    {
        string working = token.Trim();

        NetworkCouplingType coupling;
        SupplyNetworkTopologyType forwardTopology;
        SupplyNetworkTopologyType? reverseTopology = null;
        string modifiersText = string.Empty;

        if (
            working.StartsWith(
                "Net:CL(",
                StringComparison.OrdinalIgnoreCase))
        {
            int closeIndex = working.IndexOf(')');

            if (closeIndex < 0)
            {
                throw new FormatException(
                    "Closed-loop network token is missing ')'.");
            }

            string core =
                working.Substring(
                    "Net:CL(".Length,
                    closeIndex - "Net:CL(".Length);

            string[] parts =
                core.Split(
                    ';',
                    StringSplitOptions.TrimEntries);

            if (parts.Length != 2 ||
                !parts[0].StartsWith(
                    "F:",
                    StringComparison.OrdinalIgnoreCase) ||
                !parts[1].StartsWith(
                    "R:",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException(
                    "Closed-loop network must use " +
                    "Net:CL(F:<topology>;R:<topology>).");
            }

            coupling = NetworkCouplingType.ClosedLoop;

            forwardTopology =
                UniversalNotationTokenCatalog
                    .ParseNetworkTopologyCode(
                        parts[0][2..]);

            reverseTopology =
                UniversalNotationTokenCatalog
                    .ParseNetworkTopologyCode(
                        parts[1][2..]);

            if (closeIndex + 1 < working.Length)
            {
                if (working[closeIndex + 1] != ':')
                {
                    throw new FormatException(
                        "Invalid network modifier separator.");
                }

                modifiersText =
                    working[(closeIndex + 2)..];
            }
        }
        else
        {
            string[] parts =
                working.Split(
                    ':',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries);

            if (parts.Length < 2 ||
                !parts[0].Equals(
                    "Net",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new FormatException(
                    $"Invalid network token '{token}'.");
            }

            int modifierStart;

            if (
                parts.Length >= 3 &&
                parts[1].Equals(
                    "R",
                    StringComparison.OrdinalIgnoreCase))
            {
                coupling = NetworkCouplingType.ReverseOnly;

                reverseTopology =
                    UniversalNotationTokenCatalog
                        .ParseNetworkTopologyCode(
                            parts[2]);

                forwardTopology =
                    SupplyNetworkTopologyType.Unknown;

                modifierStart = 3;
            }
            else
            {
                coupling = NetworkCouplingType.ForwardOnly;

                forwardTopology =
                    UniversalNotationTokenCatalog
                        .ParseNetworkTopologyCode(
                            parts[1]);

                modifierStart = 2;
            }

            modifiersText =
                string.Join(
                    ":",
                    parts.Skip(modifierStart));
        }

        int? echelonCount = null;
        bool hasCycles = false;
        bool hasMultiSourcing = false;
        bool hasTransshipment = false;

        if (!string.IsNullOrWhiteSpace(modifiersText))
        {
            foreach (
                string modifier
                in modifiersText.Split(
                    ':',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries))
            {
                if (
                    modifier.StartsWith(
                        "E",
                        StringComparison.OrdinalIgnoreCase))
                {
                    if (!int.TryParse(
                            modifier[1..],
                            out int parsedEchelon) ||
                        parsedEchelon < 0)
                    {
                        throw new FormatException(
                            $"Invalid echelon modifier '{modifier}'.");
                    }

                    echelonCount = parsedEchelon;
                }
                else if (
                    modifier.Equals(
                        "CY",
                        StringComparison.OrdinalIgnoreCase))
                {
                    hasCycles = true;
                }
                else if (
                    modifier.Equals(
                        "MS",
                        StringComparison.OrdinalIgnoreCase))
                {
                    hasMultiSourcing = true;
                }
                else if (
                    modifier.Equals(
                        "TS",
                        StringComparison.OrdinalIgnoreCase))
                {
                    hasTransshipment = true;
                }
                else
                {
                    throw new FormatException(
                        $"Unknown network modifier '{modifier}'.");
                }
            }
        }

        return new UniversalNetworkNotation
        {
            Coupling = coupling,
            ForwardTopology = forwardTopology,
            ReverseTopology = reverseTopology,
            EchelonCount = echelonCount,
            HasCycles = hasCycles,
            HasMultiSourcing = hasMultiSourcing,
            HasTransshipment = hasTransshipment
        };
    }

    private static UniversalNotationBeta ParseStructuredBeta(string section)
    {
        if (section.Equals("None", StringComparison.OrdinalIgnoreCase))
            return new UniversalNotationBeta();

        var features = new List<UniversalNotationFeature>();
        var qualifiers = new List<UniversalTemporalQualifier>();
        var conditions = new List<UniversalSemanticCondition>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in section.Split(';', StringSplitOptions.TrimEntries))
        {
            var open = group.IndexOf('[');
            if (open <= 0 || !group.EndsWith(']'))
                throw new FormatException($"Invalid structured beta group '{group}'.");

            var key = group[..open].Trim();
            var content = group[(open + 1)..^1];
            if (!keys.Add(key))
                throw new FormatException($"Duplicate structured beta group '{key}'.");
            if (content.Split(',', StringSplitOptions.TrimEntries)
                .Any(token => token.Length == 0 || token.Equals("None", StringComparison.OrdinalIgnoreCase)))
                throw new FormatException($"Structured beta group '{key}' requires non-empty tokens.");

            var beta = ParseBeta(content, UniversalNotationScheme.StructuredVersion);
            var expected = UniversalNotationRenderer.GroupBeta(beta);
            if (expected.Count != 1 || !expected[0].Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"Structured beta group '{key}' contains tokens from another group.");

            features.AddRange(beta.Features);
            qualifiers.AddRange(beta.TemporalQualifiers);
            conditions.AddRange(beta.SemanticConditions);
        }

        return new UniversalNotationBeta(features, qualifiers, conditions);
    }

    private static UniversalNotationBeta ParseBeta(
        string section, string version)
    {
        if (
            section.Equals(
                "None",
                StringComparison.OrdinalIgnoreCase))
        {
            return new UniversalNotationBeta();
        }

        string[] tokens =
            section.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries |
                StringSplitOptions.TrimEntries);

        var features =
            new List<UniversalNotationFeature>();

        var temporalQualifiers =
            new List<UniversalTemporalQualifier>();

        var semanticConditions =
            new List<UniversalSemanticCondition>();

        foreach (string token in tokens)
        {
            if (
                UniversalNotationTokenCatalog
                    .TryParseTemporalQualifier(
                        token,
                        out UniversalTemporalQualifier? qualifier))
            {
                temporalQualifiers.Add(
                    qualifier!);

                continue;
            }

            if (
                UniversalNotationTokenCatalog
                    .TryParseSemanticCondition(
                        token,
                        out UniversalSemanticCondition semanticCondition))
            {
                semanticConditions.Add(
                    semanticCondition);

                continue;
            }

            if (!UniversalNotationTokenCatalog.TryParseFeature(
                    token,
                    out UniversalNotationFeature feature))
            {
                throw new FormatException(
                    $"Unknown beta token '{token}'.");
            }

            if (!UniversalNotationScheme.SupportsExtendedFeatures(version) && UniversalNotationScheme.RequiresExtendedVersion(feature))
                throw new FormatException($"Beta token '{token}' requires notation scheme 2 or later.");
            features.Add(feature);
        }

        return new UniversalNotationBeta(
            features,
            temporalQualifiers,
            semanticConditions);
    }

    private static UniversalNotationGamma ParseGamma(
        string section)
    {
        UniversalObjectiveKind objective =
            section.Trim().ToUpperInvariant() switch
            {
                "OBJ:ECON" =>
                    UniversalObjectiveKind.Economic,
                "OBJ:MULTI" =>
                    UniversalObjectiveKind.MultipleObjectives,
                "OBJ:FIN" =>
                    UniversalObjectiveKind.Financial,
                "OBJ:SUST" =>
                    UniversalObjectiveKind.Sustainability,
                "OBJ:SERVICE" =>
                    UniversalObjectiveKind.ServiceLevel,
                "OBJ:?" =>
                    UniversalObjectiveKind.Unknown,
                _ => throw new FormatException(
                    $"Unknown gamma token '{section.Trim()}'.")
            };

        return new UniversalNotationGamma
        {
            Objective = objective
        };
    }
}
