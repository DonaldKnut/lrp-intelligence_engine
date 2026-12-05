namespace Lrp.Application.Chat;

public sealed class TaxKnowledgeChunk
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Category { get; init; }
    public required string Body { get; init; }
    public required IReadOnlyList<string> Tags { get; init; }
    public string? OfficialHint { get; init; }
    public string? DidYouKnow { get; init; }
}

/// <summary>
/// Curated Nigerian tax / compliance corpus for grounded retrieval (not a substitute for counsel).
/// Rates and rules change via Finance Acts — always tell users to verify current FIRS/State IRS notices.
/// </summary>
public static class NigeriaTaxKnowledgeBase
{
    public static readonly IReadOnlyList<TaxKnowledgeChunk> Chunks =
    [
        new()
        {
            Id = "constitutional-framework",
            Title = "Who taxes what in Nigeria",
            Category = "framework",
            Tags = ["constitution", "firs", "state", "lga", "jurisdiction", "federal", "powers"],
            OfficialHint = "1999 Constitution (as amended); Taxes and Levies (Approved List for Collection) Act",
            DidYouKnow = "Nigeria’s tax system is multi-tier: Federal (FIRS), State Internal Revenue Services, and Local Governments — confusing jurisdiction is a common compliance failure.",
            Body = """
Nigeria’s taxing powers are split across tiers of government:
- Federal Inland Revenue Service (FIRS): companies income tax, petroleum profits / hydrocarbon taxes (regime-dependent), VAT (administered federally), stamp duties (certain instruments), tertiary education tax, and other federal taxes.
- State Internal Revenue Services (e.g. LIRS in Lagos): personal income tax of individuals resident in the state (PAYE for employees), direct assessment, withholding tax on individuals, land use charges/related levies as applicable, and some stamp duties.
- Local Governments: permitted levies on the approved list (e.g. shop rates, outdoor advertising in some contexts) — not a free-for-all of new taxes.
Conflict often arises when an LGA or agency invents a levy outside the approved list. Revenue officers should map each stream to a lawful head of charge.
"""
        },
        new()
        {
            Id = "paye-pit",
            Title = "PAYE / Personal Income Tax",
            Category = "pit",
            Tags = ["paye", "pit", "salary", "employee", "employer", "withholding", "personal income", "band", "relief"],
            OfficialHint = "Personal Income Tax Act (PITA) as amended; State IRS PAYE regulations; Finance Acts",
            DidYouKnow = "Employers are agents of the tax authority for PAYE — late remittance can attract penalties and interest even if the employee already ‘paid’ via payroll deduction.",
            Body = """
PAYE is how employees’ Personal Income Tax is collected monthly by employers and remitted to the relevant State IRS (or FIRS for certain categories such as members of the Armed Forces, Police, Foreign Service, and residents of the FCT in applicable cases).
Core compliance duties for employers:
1) Register for PAYE with the correct State IRS.
2) Deduct tax using current bands, reliefs, and approved computation rules (including Consolidated Relief Allowance where applicable under prevailing law).
3) Remit within the statutory timeline (commonly by the 10th of the following month — confirm current State IRS circular).
4) File employer returns and issue/keep evidence of remittance.
5) Keep payroll, contracts, and tax computation workpapers for audit.
Effects of failure: back-duty assessments, penalties, interest, possible restriction of tax clearance, reputational and procurement blockers for government-facing businesses.
Always verify current bands and reliefs after each Finance Act — do not hard-code outdated schedules into advice.
"""
        },
        new()
        {
            Id = "vat",
            Title = "Value Added Tax (VAT)",
            Category = "vat",
            Tags = ["vat", "7.5", "invoice", "input", "output", "firs", "exempt", "zero"],
            OfficialHint = "VAT Act as amended; FIRS VAT guidelines; Finance Acts (rate currently commonly cited at 7.5%)",
            DidYouKnow = "Not every receipt is VATable — exempt and zero-rated supplies are different, and misclassification is a frequent audit finding.",
            Body = """
VAT is a consumption tax administered by FIRS on taxable supplies of goods and services.
Typical compliance cycle:
- Register when required (thresholds and rules evolve — check FIRS).
- Charge VAT on taxable outputs; claim allowable input VAT subject to rules.
- Issue compliant tax invoices.
- File and remit on FIRS timelines (historically monthly; confirm current filing calendar).
Exempt vs zero-rated matters: exempt supplies generally do not allow input recovery the same way; zero-rated are taxable at 0% with different recovery implications.
Revenue intelligence angle: sudden VAT spikes/drops by LGA or sector can signal registration gaps, under-declaration, or classification issues — investigate with geo/authz-safe aggregates, not by exposing taxpayer-level PII.
"""
        },
        new()
        {
            Id = "cit",
            Title = "Companies Income Tax (CIT)",
            Category = "cit",
            Tags = ["cit", "company", "corporate", "profit", "firs", "small company", "assessable"],
            OfficialHint = "Companies Income Tax Act (CITA); Finance Acts (including small company reliefs where in force)",
            DidYouKnow = "‘Small company’ reliefs (where available under current Finance Act definitions) can materially change effective rates — size and turnover tests matter.",
            Body = """
CIT taxes the profits of companies accruing in, derived from, brought into, or received in Nigeria (subject to detailed sourcing rules and treaties).
Filing: self-assessment returns to FIRS with audited accounts where required; instalment/payment on account rules may apply.
Related obligations often travel with CIT: Tertiary Education Tax (TET), and for some groups transfer-pricing documentation.
Effects: CIT gaps show up in collection vs GDP/sector benchmarks; intelligence products should separate observed collections from forecasts and never invent unpaid assessments.
"""
        },
        new()
        {
            Id = "wht",
            Title = "Withholding Tax (WHT)",
            Category = "wht",
            Tags = ["wht", "withholding", "contract", "rent", "dividend", "interest", "royalty", "credit"],
            OfficialHint = "PITA/CITA WHT provisions; FIRS and State IRS WHT rate circulars",
            DidYouKnow = "WHT is usually a payment on account of the recipient’s tax — wrong rate or wrong authority (State vs FIRS) creates both under-remittance and credit disputes.",
            Body = """
WHT is deducted at source on specified payments (e.g. contracts, rent, dividends, interest, royalties — categories and rates differ and change).
Key controls:
- Correct rate for the payment type and residency of the recipient.
- Remit to the correct authority (individual vs corporate; State vs FIRS).
- Issue WHT credit notes so beneficiaries can claim credits.
Revenue ops: monitoring WHT vs contract awards by geography can highlight leakage, but aggregation thresholds must protect small-cell disclosure.
"""
        },
        new()
        {
            Id = "tin-tcc",
            Title = "TIN, registration, and Tax Clearance",
            Category = "compliance",
            Tags = ["tin", "registration", "tcc", "tax clearance", "identity", "firs", "state"],
            OfficialHint = "FIRS TIN processes; State IRS registration; Tax Clearance Certificate practice",
            DidYouKnow = "A Tax Clearance Certificate is often a gate for government contracts and banking/regulatory processes — collection strategy and compliance enablement are linked.",
            Body = """
Tax Identification Number (TIN) uniquely identifies taxpayers across systems. Registration with FIRS and/or State IRS is foundational.
Tax Clearance Certificates (TCCs) evidence that returns/payments are in order for a period — requirements and issuance rules should be confirmed with the issuing authority.
For LRP: internal PAYE profile IDs are system identifiers for the platform — they are not official FIRS/State tax IDs unless an authorized issuer integration says so.
"""
        },
        new()
        {
            Id = "penalties",
            Title = "Penalties, interest, and enforcement effects",
            Category = "enforcement",
            Tags = ["penalty", "interest", "enforcement", "audit", "assessment", "distraint", "offence"],
            OfficialHint = "Relevant tax statutes’ penalty/interest sections; FIRS/State IRS enforcement manuals",
            DidYouKnow = "Interest often runs automatically on unpaid tax; penalties can stack separately — ‘we remitted late but in full’ can still be expensive.",
            Body = """
Typical enforcement ladder (varies by tax type and authority):
1) Query / additional assessment after audit or risk review.
2) Statutory penalties for late filing, late payment, incorrect returns, or failure to deduct/remit.
3) Interest on unpaid tax.
4) Recovery actions (demand notices, garnishee-like processes where available, distraint in some regimes, prosecution for offences).
Business effects: cash-flow shock, procurement disqualification, director/officer exposure in serious cases, and loss of trust with counterparties.
Intelligence products should frame anomalies as signals for investigation — not as proven fraud — unless a competent authority has determined otherwise.
"""
        },
        new()
        {
            Id = "finance-acts",
            Title = "Finance Acts and keeping advice current",
            Category = "framework",
            Tags = ["finance act", "amendment", "rate change", "policy", "budget"],
            OfficialHint = "Annual Finance Acts; Appropriation; FIRS public notices",
            DidYouKnow = "Many ‘permanent’ tax rules in Nigeria are actually moving targets updated almost yearly through Finance Acts.",
            Body = """
Nigeria frequently adjusts tax policy through Finance Acts tied to the federal budget cycle. Rates, thresholds, incentives, and administrative rules can change with little operational lag.
Robust advisory behaviour:
- Cite the concept and the need to check the latest Finance Act/FIRS circular.
- Prefer process and control guidance over frozen numeric tables when uncertain.
- Separate law/policy explanation from live revenue figures pulled from LRP SQL/EBS.
"""
        },
        new()
        {
            Id = "state-vs-federal",
            Title = "State IRS vs FIRS — practical splits",
            Category = "framework",
            Tags = ["lirs", "state irs", "firs", "paye", "cit", "conflict", "double"],
            OfficialHint = "PITA; CITA; Taxes and Levies Approved List; judicial authorities on tax jurisdiction",
            DidYouKnow = "Double taxation disputes often come from overlapping claims (e.g. which State gets PAYE for remote/hybrid workers) — residency and place-of-work rules matter.",
            Body = """
Rule of thumb (always verify):
- Company profits → FIRS (CIT).
- Employee PAYE → State of residence (with notable federal exceptions).
- VAT → FIRS.
- WHT → depends on the underlying tax and taxpayer type.
Agencies building LGA/ward dashboards should not blur federal VAT with state PAYE into one ‘tax’ KPI without labelling the legal head of charge.
"""
        },
        new()
        {
            Id = "employer-checklist",
            Title = "Employer compliance checklist (Nigeria)",
            Category = "compliance",
            Tags = ["checklist", "employer", "payroll", "compliance", "controls", "audit ready"],
            OfficialHint = "State IRS employer guides; PITA; labour + tax intersection",
            DidYouKnow = "Many assessments start from weak payroll master data: ghost workers, wrong residency State, or benefits-in-kind omitted from PAYE.",
            Body = """
High-value controls for employers:
1) Correct State IRS registration and remittance accounts.
2) Accurate employee residency / location coding.
3) Include taxable benefits and allowances per current rules.
4) Reconcile payroll gross → PAYE → remittance schedule monthly.
5) Archive payment evidence and returns.
6) Monitor contractors: employee vs independent contractor misclassification shifts PAYE vs WHT.
7) Prepare for joint labour/tax reviews after expansion or M&A.
LRP can support supervision with geo-aggregated collection trends — not by exposing individual payslips through the chat channel.
"""
        },
        new()
        {
            Id = "lga-revenue",
            Title = "LGA and IGR intelligence lens",
            Category = "igr",
            Tags = ["lga", "igr", "levy", "approved list", "street", "ward", "collections"],
            OfficialHint = "Taxes and Levies (Approved List for Collection) Act; State/LGA bye-laws consistent with the list",
            DidYouKnow = "Illegal or ultra vires levies create both citizen distrust and fragile IGR — sustainable revenue needs lawful heads of charge.",
            Body = """
Internally generated revenue (IGR) analysis for States/LGAs should tag each stream to a lawful levy/tax.
Chat + analytics design:
- Use authorized geography only.
- Suppress small cells below disclosure thresholds.
- Explain whether a number is observed collection, forecast, or anomaly score.
- Pair ‘what happened to collections in Ward X?’ with compliance context (registration drives, enforcement calendars, seasonal patterns) without naming taxpayers.
"""
        },
        new()
        {
            Id = "incentives",
            Title = "Incentives and special regimes (overview)",
            Category = "policy",
            Tags = ["pioneer", "incentive", "oil", "gas", "free zone", "exemption", "relief"],
            OfficialHint = "Industrial Development (Income Tax Relief) / pioneer frameworks; oil & gas fiscal laws; export free zone rules — as applicable",
            DidYouKnow = "Incentives reduce tax expenditure for government — intelligence should track relief uptake separately from baseline collections where data allows.",
            Body = """
Nigeria uses incentives (pioneer status, sector reliefs, free/export zones, oil & gas fiscal terms) to attract investment. Each has eligibility, certification, and clawback risks.
Advice posture: explain the existence and compliance conditions at a high level; send users to the granting authority for eligibility determinations. Never invent a company’s incentive status in chat.
"""
        },
        new()
        {
            Id = "data-ethics",
            Title = "Tax data ethics in revenue intelligence",
            Category = "ethics",
            Tags = ["privacy", "pii", "disclosure", "ethics", "ndpr", "secrecy"],
            OfficialHint = "Tax secrecy provisions; NDPR; organisational data policies",
            DidYouKnow = "Tax administrations worldwide treat taxpayer secrecy as foundational — analytics platforms must enforce it technically, not only in policy PDFs.",
            Body = """
LRP chat must:
- Never dump raw taxpayer PII into model prompts unless explicitly permitted by policy.
- Prefer aggregated, authorization-scoped metrics from SQL/EBS.
- Label uncertainty; distinguish law explanation from live figures.
- Refuse requests to bypass geography/agency authorization.
NDPR and tax secrecy expectations reinforce minimization, purpose limitation, and access control.
"""
        }
    ];

    public static IReadOnlyList<TaxKnowledgeChunk> Retrieve(string question, int take = 5)
    {
        var tokens = Tokenize(question);
        var scored = Chunks
            .Select(c => new
            {
                Chunk = c,
                Score = Score(c, tokens, question)
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(take)
            .Select(x => x.Chunk)
            .ToList();

        if (scored.Count == 0)
        {
            // Always ground general tax chats with framework + ethics + finance-acts.
            return Chunks.Where(c => c.Id is "constitutional-framework" or "finance-acts" or "data-ethics").ToList();
        }

        return scored;
    }

    private static int Score(TaxKnowledgeChunk chunk, HashSet<string> tokens, string question)
    {
        var score = 0;
        foreach (var tag in chunk.Tags)
        {
            if (tokens.Contains(tag) || question.Contains(tag, StringComparison.OrdinalIgnoreCase))
                score += 3;
        }

        foreach (var word in Tokenize(chunk.Title + " " + chunk.Category))
        {
            if (tokens.Contains(word)) score += 2;
        }

        foreach (var word in tokens)
        {
            if (chunk.Body.Contains(word, StringComparison.OrdinalIgnoreCase))
                score += 1;
        }

        return score;
    }

    private static HashSet<string> Tokenize(string text) =>
        text.ToLowerInvariant()
            .Split([' ', '\n', '\t', ',', '.', '?', '!', ';', ':', '/', '-', '(', ')'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length > 2)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
