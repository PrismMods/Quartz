using System.Collections.Generic;
namespace Quartz.Features.Optimizer;
public static class DecoTagMatcher {
    public static bool SharesAnyTag(HashSet<string> expected, HashSet<string> actual) {
        if(expected == null || actual == null || expected.Count == 0 || actual.Count == 0) return false;
        if(expected.Count <= actual.Count) {
            foreach(string tag in expected)
                if(actual.Contains(tag)) return true;
            return false;
        }
        foreach(string tag in actual)
            if(expected.Contains(tag)) return true;
        return false;
    }
}
