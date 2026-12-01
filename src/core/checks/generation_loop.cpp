#include "core/checks/generation_loop.hpp"

#include <algorithm>

namespace {

void count_failures(const def::GameDefinition& game, const std::vector<CheckResult>& results,
                    std::vector<CheckFailures>& failures) {
    for (const auto& r : results) {
        if (!r.ran || r.passed) continue;
        auto it = std::find_if(failures.begin(), failures.end(),
                               [&](const CheckFailures& f) { return f.id == r.id; });
        if (it == failures.end()) {
            CheckFailures f;
            f.id = r.id;
            f.label = r.label;
            for (const auto& c : game.goal.checks)
                if (c.id == r.id) f.hint = c.hint;
            failures.push_back(f);
            it = failures.end() - 1;
        }
        ++it->count;
    }
}

void sort_failures(std::vector<CheckFailures>& failures) {
    std::stable_sort(failures.begin(), failures.end(),
                     [](const CheckFailures& a, const CheckFailures& b) { return a.count > b.count; });
}

}  // namespace

GenerationReport generate_until_pass(const def::GameDefinition& game,
                                     const GeneratorSource& source, uint64_t seed) {
    GenerationReport report;
    report.try_limit = std::max(1, game.generator.try_limit.value);
    for (int t = 0; t < report.try_limit; ++t) {
        Level level = source.generate(game, seed + (uint64_t)t);
        std::vector<CheckResult> results = run_checks(game, level);
        report.tries = t + 1;
        count_failures(game, results, report.failures);
        const bool passed = all_passed(results);
        if (t == 0 || passed) {
            report.level = std::move(level);
            report.results = std::move(results);
            report.seed = seed + (uint64_t)t;
        }
        if (passed) {
            report.passed = true;
            break;
        }
    }
    sort_failures(report.failures);
    return report;
}

GenerationReport check_level(const def::GameDefinition& game, const Level& level) {
    GenerationReport report;
    report.level = level;
    report.results = run_checks(game, level);
    report.tries = 1;
    report.try_limit = 1;
    report.passed = all_passed(report.results);
    count_failures(game, report.results, report.failures);
    return report;
}
