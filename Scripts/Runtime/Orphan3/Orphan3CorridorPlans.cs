using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SilentHillPort.Orphan3
{
    // Reference v1.8.0 corridor branch replay, derived from the 124-view
    // Orphan3_Corridor_View_Audit.csv (not original assets or executable Java).
    // Each area/facing is unique across all three original layouts.
    internal static class Orphan3CorridorPlans
    {
        private static readonly string[] Plans =
        {
            "rspT c:7@0", // 26 / 0
            "rsqT", // 26 / 1
            "rsqw c:99@1", // 26 / 2
            "rspy c:17@3 d:171@6", // 26 / 3
            "rsuw c:8@1", // 27 / 0
            "rspqT", // 27 / 1
            "rsT c:98@0", // 27 / 2
            "rspqT", // 27 / 3
            "rspT", // 28 / 0
            "rsqT", // 28 / 1
            "rsqw", // 28 / 2
            "rsp c:30@5 c:24@3 c:215@6 d:185@6 c:41@4", // 28 / 3
            "rsuw", // 29 / 0
            "rspT", // 29 / 1
            "rsT", // 29 / 2
            "rsqT", // 29 / 3
            "rspT", // 30 / 0
            "rsT c:0@0", // 30 / 1
            "rsqT", // 30 / 2
            "rsu c:54@6 d:157@6", // 30 / 3
            "rspqT c:14@0", // 31 / 0
            "rsvw c:9@5", // 31 / 1
            "rspqT", // 31 / 2
            "rsv d:168@5", // 31 / 3
            "rspqT c:21@0", // 32 / 0
            "rsvw", // 32 / 1
            "rspqT c:28@0", // 32 / 2
            "rsz c:212@5 d:182@5 c:38@3 c:81@2 d:163@2 c:68@6 c:62@4", // 32 / 3
            "rspqT", // 33 / 0
            "rsqw c:1@1", // 33 / 1
            "rspqxyz d:170@2", // 33 / 2
            "rsp c:51@5 d:154@5 c:75@6", // 33 / 3
            "rsuvw", // 34 / 0
            "rspqT", // 34 / 1
            "rsuvw d:167@1", // 34 / 2
            "rspqT", // 34 / 3
            "rspqxyz", // 35 / 0
            "rspyz c:16@5 c:12@6", // 35 / 1
            "rspqT d:166@0", // 35 / 2
            "rsqxz c:88@2", // 35 / 3
            "rspqT c:35@0", // 36 / 0
            "rsyz c:23@5 c:31@3", // 36 / 1
            "rspqT c:210@0 d:180@0", // 36 / 2
            "rsw c:78@1 d:160@1 c:65@5 c:59@3", // 36 / 3
            "rspqT", // 37 / 0
            "rsvz c:4@2", // 37 / 1
            "rspqT c:49@0 d:152@0", // 37 / 2
            "rsxz c:72@5", // 37 / 3
            "rspqT", // 38 / 0
            "rsu d:169@3 c:19@6", // 38 / 1
            "rspqT", // 38 / 2
            "rsuw c:85@1", // 38 / 3
            "rsqT c:56@0", // 39 / 0
            "rs c:37@5 c:213@3 d:183@3 c:26@6 c:34@4", // 39 / 1
            "rspT c:63@0", // 39 / 2
            "rsT c:77@0 d:159@0", // 39 / 3
            "rspqT", // 40 / 0
            "rsy c:52@3 d:155@3", // 40 / 1
            "rspqT c:70@0", // 40 / 2
            "rsuw", // 40 / 3
            "rsqT", // 41 / 0
            "rsqx d:172@4", // 41 / 1
            "rspw c:94@3 d:148@3", // 41 / 2
            "rspT c:84@0", // 41 / 3
            "rsvw c:86@5", // 42 / 0
            "rspT", // 42 / 1
            "rsT", // 42 / 2
            "rsqT c:91@0 d:145@0", // 42 / 3
            "rsqT", // 43 / 0
            "rsq c:73@3 c:55@4 d:158@4", // 43 / 1
            "rspw", // 43 / 2
            "rspT", // 43 / 3
            "rsvw", // 44 / 0
            "rspT", // 44 / 1
            "rsT", // 44 / 2
            "rsqT", // 44 / 3
            "rsT c:154@0", // 45 / 0
            "rsqT", // 45 / 1
            "rsvz c:165@2", // 45 / 2
            "rspT", // 45 / 3
            "rspw c:155@1", // 46 / 0
            "rspqT", // 46 / 1
            "rsqw c:162@1", // 46 / 2
            "rspq c:114@5 c:108@3 c:222@6 d:185@6 c:125@4", // 46 / 3
            "rsuz c:158@2", // 47 / 0
            "rspT", // 47 / 1
            "rsT c:161@0", // 47 / 2
            "rsqT", // 47 / 3
            "rspqT c:105@0", // 48 / 0
            "rsuvw", // 48 / 1
            "rspqT c:112@0", // 48 / 2
            "rsz c:219@5 d:182@5 c:122@3 c:151@2 c:145@6 c:139@4", // 48 / 3
            "rspqT c:119@0", // 49 / 0
            "rsxyz c:107@5 c:115@3", // 49 / 1
            "rspqT c:217@0 d:180@0", // 49 / 2
            "rsw c:148@1 c:142@5 c:136@3", // 49 / 3
            "rsqT c:133@0", // 50 / 0
            "rs c:121@5 c:220@3 d:183@3 c:110@6 c:118@4", // 50 / 1
            "rspT c:140@0", // 50 / 2
            "rsT c:147@0", // 50 / 3
            "rsT", // 51 / 0
            "rsqT", // 51 / 1
            "rsvz c:207@2", // 51 / 2
            "rspT", // 51 / 3
            "rspw", // 52 / 0
            "rspqT", // 52 / 1
            "rsqw c:204@1", // 52 / 2
            "rspq c:171@3 c:229@6 d:185@6 c:181@4", // 52 / 3
            "rsuz", // 53 / 0
            "rspT", // 53 / 1
            "rsT c:203@0", // 53 / 2
            "rsqT", // 53 / 3
            "rspqT c:168@0", // 54 / 0
            "rsuvw", // 54 / 1
            "rspqT", // 54 / 2
            "rsz c:226@5 d:182@5 c:178@3 c:200@2 d:177@2 c:195@4", // 54 / 3
            "rspqT c:175@0", // 55 / 0
            "rsxyz c:170@5", // 55 / 1
            "rspqT c:224@0 d:180@0", // 55 / 2
            "rsw c:197@1 d:174@1 c:192@3", // 55 / 3
            "rsqT c:189@0", // 56 / 0
            "rs c:177@5 c:227@3 d:183@3 c:173@6", // 56 / 1
            "rspT", // 56 / 2
            "rsT c:196@0 d:173@0", // 56 / 3
        };

        internal sealed class Placement
        {
            public int Kind, VisualId, Index;
        }

        internal static string Plan(int area, int facing)
        {
            if (area < 26 || area > 56 || facing < 0 || facing > 3)
                throw new InvalidDataException("Unknown corridor view.");
            return Plans[(area - 26) * 4 + facing];
        }

        // Central elevator door visual IDs 210/217/224, at placement index 0.
        internal static bool IsElevatorView(int area, int facing)
        {
            return facing == 2 && (area == 36 || area == 49 || area == 55);
        }

        internal static IEnumerable<int> BackdropRows(int area, int facing)
        {
            string flags = Plan(area, facing).Split(' ')[0];
            foreach (char flag in flags)
            {
                switch (flag)
                {
                    case 'r': yield return 10; break;
                    case 's': yield return 11; break;
                    case 'p': yield return 8; break;
                    case 'q': yield return 9; break;
                    case 'T': yield return 12; yield return 13; break;
                    case 'u': yield return 4; break;
                    case 'v': yield return 5; break;
                    case 'w': yield return 6; yield return 7; break;
                    case 'x': yield return 2; break;
                    case 'y': yield return 3; break;
                    case 'z': yield return 0; yield return 1; break;
                    default: throw new InvalidDataException("Unknown backdrop flag " + flag);
                }
            }
        }

        internal static IEnumerable<Placement> Placements(int area, int facing)
        {
            string[] parts = Plan(area, facing).Split(' ');
            for (int i = 1; i < parts.Length; i++)
            {
                string[] value = parts[i].Substring(2).Split('@');
                yield return new Placement
                {
                    Kind = parts[i][0] == 'c' ? 0 : 2,
                    VisualId = int.Parse(value[0], CultureInfo.InvariantCulture),
                    Index = int.Parse(value[1], CultureInfo.InvariantCulture)
                };
            }
        }
    }
}
