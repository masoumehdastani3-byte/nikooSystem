using System;
using System.Collections.Generic;
using System.Linq;
using NikooSystem.Helpers;
using NikooSystem.Models.Store;
using NikooSystem.Services.Data;

namespace NikooSystem.Services
{
    /// <summary>The relationship coach's exercises, members and check-ins. Private notes are not listed for the panel.</summary>
    public static class CoachStore
    {
        private static readonly object Gate = new object();

        public static void Ensure(string companyCode)
        {
            if (string.IsNullOrWhiteSpace(companyCode)) return;
            lock (Gate)
            {
                var rows = NikooDb.List(NikooTables.CoachExercises, companyCode);
                var byKey = new Dictionary<string, CoachExercise>();
                foreach (var row in rows) byKey[row.Week + ":" + row.Day] = row;
                var insert = new List<CoachExercise>();
                var dirty = new List<CoachExercise>();
                foreach (var seed in CoachProgram.Core())
                {
                    CoachExercise row;
                    if (!byKey.TryGetValue(seed.Week + ":" + seed.Day, out row))
                    {
                        insert.Add(seed);
                        continue;
                    }
                    if (row.Title == seed.Title && row.Instruction == seed.Instruction
                        && row.GoldenRule == seed.GoldenRule && row.IfAlone == seed.IfAlone && row.Easy == seed.Easy)
                        continue;
                    row.Title = seed.Title;
                    row.Instruction = seed.Instruction;
                    row.GoldenRule = seed.GoldenRule;
                    row.IfAlone = seed.IfAlone;
                    row.Easy = seed.Easy;
                    dirty.Add(row);
                }
                if (insert.Count == 0 && dirty.Count == 0) return;
                using (var tx = NikooDb.Begin())
                {
                    foreach (var seed in insert)
                    {
                        seed.Id = NikooDb.NextId(NikooTables.CoachExercises, companyCode, tx);
                        NikooDb.Insert(NikooTables.CoachExercises, seed, companyCode, tx);
                    }
                    foreach (var row in dirty)
                        NikooDb.Update(NikooTables.CoachExercises, row, companyCode, tx);
                    tx.Commit();
                }
            }
        }

        public static List<CoachExercise> Exercises(string companyCode)
        {
            Ensure(companyCode);
            return NikooDb.List(NikooTables.CoachExercises, companyCode, "[Week], [Day]");
        }

        public static CoachExercise Exercise(string companyCode, int week, int day)
        {
            return Exercises(companyCode).FirstOrDefault(e => e.Week == week && e.Day == day);
        }

        public static CoachExercise Exercise(string companyCode, int id)
        {
            return NikooDb.Get(NikooTables.CoachExercises, NikooDb.Key(companyCode, id));
        }

        public static void SaveExercise(string companyCode, CoachExercise exercise)
        {
            var stored = Exercise(companyCode, exercise.Id);
            if (stored == null) return;
            stored.Title = Clip(exercise.Title, 160);
            stored.Instruction = Clip(exercise.Instruction, 2000);
            stored.GoldenRule = Clip(exercise.GoldenRule, 400);
            stored.IfAlone = Clip(exercise.IfAlone, 2000);
            stored.Easy = Clip(exercise.Easy, 800);
            NikooDb.Update(NikooTables.CoachExercises, stored, companyCode);
        }

        public static long Price(string companyCode)
        {
            var row = NikooDb.Get(NikooTables.CoachSettings, NikooDb.Key(companyCode, 1));
            return row == null || row.Price < 0 ? 0 : row.Price;
        }

        public static void SavePrice(string companyCode, long price)
        {
            if (price < 0) price = 0;
            NikooDb.Upsert(NikooTables.CoachSettings, new CoachSettings { Id = 1, Price = price }, companyCode);
        }

        public static CoachMember Member(string companyCode, int customerId)
        {
            return NikooDb.Query(NikooTables.CoachMembers, new Row
            {
                ["CompanyCode"] = companyCode,
                ["CustomerId"] = customerId
            }).FirstOrDefault();
        }

        public static CoachMember MemberByAuthority(string companyCode, string authority)
        {
            if (string.IsNullOrWhiteSpace(authority)) return null;
            return NikooDb.Query(NikooTables.CoachMembers, new Row
            {
                ["CompanyCode"] = companyCode,
                ["PayAuthority"] = authority
            }).FirstOrDefault();
        }

        public static List<CoachMember> Members(string companyCode)
        {
            return NikooDb.List(NikooTables.CoachMembers, companyCode, "[Id]");
        }

        public static CoachMember SaveMember(string companyCode, CoachMember member)
        {
            lock (Gate)
            using (var tx = NikooDb.Begin())
            {
                var stored = member.Id > 0
                    ? NikooDb.Get(NikooTables.CoachMembers, NikooDb.Key(companyCode, member.Id), tx)
                    : null;
                if (stored == null) member.Id = NikooDb.NextId(NikooTables.CoachMembers, companyCode, tx);
                NikooDb.Upsert(NikooTables.CoachMembers, member, companyCode, tx);
                tx.Commit();
                return member;
            }
        }

        public static List<CoachCheckIn> CheckIns(string companyCode, int customerId)
        {
            return NikooDb.Query(NikooTables.CoachCheckIns, new Row
            {
                ["CompanyCode"] = companyCode,
                ["CustomerId"] = customerId
            }, "[At], [Id]");
        }

        public static int CheckInsToday(string companyCode)
        {
            var start = DateTime.Today;
            return NikooDb.List(NikooTables.CoachCheckIns, companyCode).Count(c => c.At >= start);
        }

        public static void AddCheckIn(string companyCode, CoachCheckIn row)
        {
            SaveCheckIn(companyCode, row, false);
        }

        /// <summary>Writes the day. The same week and day is updated, so a later feeling does not add a second row.</summary>
        public static void SaveCheckIn(string companyCode, CoachCheckIn row)
        {
            SaveCheckIn(companyCode, row, true);
        }

        private static void SaveCheckIn(string companyCode, CoachCheckIn row, bool replaceSameDay)
        {
            lock (Gate)
            using (var tx = NikooDb.Begin())
            {
                CoachCheckIn existing = null;
                if (replaceSameDay)
                {
                    existing = NikooDb.Query(NikooTables.CoachCheckIns, new Row
                    {
                        ["CompanyCode"] = companyCode,
                        ["CustomerId"] = row.CustomerId
                    }, "[Id]", tx).FirstOrDefault(r => r.Week == row.Week && r.Day == row.Day);
                }
                row.Note = Clip(row.Note, 240);
                row.Reply = Clip(row.Reply, 400);
                row.At = DateTime.Now;
                if (existing == null)
                {
                    row.Id = NikooDb.NextId(NikooTables.CoachCheckIns, companyCode, tx);
                    NikooDb.Insert(NikooTables.CoachCheckIns, row, companyCode, tx);
                }
                else
                {
                    row.Id = existing.Id;
                    NikooDb.Upsert(NikooTables.CoachCheckIns, row, companyCode, tx);
                }
                tx.Commit();
            }
        }

        public static string Clip(string text, int max)
        {
            text = (text ?? "").Trim();
            return text.Length <= max ? text : text.Substring(0, max);
        }
    }
}
