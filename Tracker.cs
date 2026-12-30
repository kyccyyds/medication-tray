using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace MedicationTray
{
    [DataContract]
    internal sealed class Medicine
    {
        [DataMember(Name = "id", IsRequired = true)]
        public string Id { get; set; }

        [DataMember(Name = "name", IsRequired = true)]
        public string Name { get; set; }

        [DataMember(Name = "dailyTarget", IsRequired = true)]
        public int DailyTarget { get; set; }

        [DataMember(Name = "todayCount", IsRequired = true)]
        public int TodayCount { get; set; }

        [DataMember(Name = "amount", EmitDefaultValue = false)]
        public decimal? Amount { get; set; }

        [DataMember(Name = "unit", EmitDefaultValue = false)]
        public string Unit { get; set; }

        [DataMember(Name = "periods", EmitDefaultValue = false)]
        public string[] Periods { get; set; }
    }

    internal sealed class Tracker
    {
        private const int FileVersion = 1;
        private const string DateFormat = "yyyy-MM-dd";
        private static readonly string[] ValidPeriods = { "早", "中", "晚", "随时" };

        private readonly object sync = new object();
        private readonly string filePath;
        private readonly Func<DateTime> localNow;
        private readonly DataContractJsonSerializer serializer =
            new DataContractJsonSerializer(typeof(TrackerState));
        private TrackerState state;

        public Tracker(string directory, Func<DateTime> localNow = null)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("请指定服药记录的保存目录。");
            }

            string absoluteDirectory = Path.GetFullPath(directory);
            Directory.CreateDirectory(absoluteDirectory);
            filePath = Path.Combine(absoluteDirectory, "tracker.json");
            this.localNow = localNow ?? (() => DateTime.Now);

            state = Load();
            if (state == null)
            {
                Commit(CreateInitialState());
                return;
            }

            RefreshDayCore();
        }

        public IReadOnlyList<Medicine> Medicines
        {
            get
            {
                lock (sync)
                {
                    return state.Medicines.Select(CopyMedicine).ToList().AsReadOnly();
                }
            }
        }

        public Medicine LastRecorded
        {
            get
            {
                lock (sync)
                {
                    Medicine medicine = FindMedicine(state, state.LastRecordedId);
                    return medicine == null ? null : CopyMedicine(medicine);
                }
            }
        }

        public string RecordingDay
        {
            get
            {
                lock (sync)
                {
                    return state.Day;
                }
            }
        }

        public bool RefreshDay()
        {
            lock (sync)
            {
                return RefreshDayCore();
            }
        }

        public bool Record(string id)
        {
            lock (sync)
            {
                RefreshDayCore();
                Medicine medicine = FindMedicine(state, id);
                if (medicine == null || medicine.TodayCount >= medicine.DailyTarget)
                {
                    return false;
                }

                TrackerState next = CopyState();
                FindMedicine(next, id).TodayCount++;
                next.LastRecordedId = id;
                Commit(next);
                return true;
            }
        }

        public bool Undo()
        {
            lock (sync)
            {
                RefreshDayCore();
                if (state.LastRecordedId == null)
                {
                    return false;
                }

                TrackerState next = CopyState();
                FindMedicine(next, next.LastRecordedId).TodayCount--;
                next.LastRecordedId = null;
                Commit(next);
                return true;
            }
        }

        public Medicine Save(string id, string name, int dailyTarget, int todayCount,
            decimal? amount, string unit, string[] periods, string countForDay = null)
        {
            lock (sync)
            {
                RefreshDayCore();
                int index = id == null ? -1 : state.Medicines.FindIndex(medicine => medicine.Id == id);
                if (id != null && index < 0)
                {
                    throw new InvalidOperationException("找不到要修改的药品。");
                }

                if (countForDay != null && countForDay != state.Day)
                {
                    todayCount = index < 0 ? 0 : state.Medicines[index].TodayCount;
                }

                string[] selectedPeriods = periods ?? new string[0];
                Medicine replacement = new Medicine
                {
                    Id = id ?? Guid.NewGuid().ToString("N"),
                    Name = name == null ? null : name.Trim(),
                    DailyTarget = dailyTarget,
                    TodayCount = todayCount,
                    Amount = amount,
                    Unit = amount.HasValue ? unit : null,
                    Periods = selectedPeriods
                };
                ValidateMedicine(replacement);
                replacement.Periods = ValidPeriods.Where(selectedPeriods.Contains).ToArray();

                TrackerState next = CopyState();
                if (index < 0)
                {
                    next.Medicines.Add(replacement);
                }
                else
                {
                    if (next.LastRecordedId == id && next.Medicines[index].TodayCount != todayCount)
                    {
                        next.LastRecordedId = null;
                    }

                    next.Medicines[index] = replacement;
                }

                Commit(next);
                return CopyMedicine(replacement);
            }
        }

        public void Remove(string id)
        {
            lock (sync)
            {
                RefreshDayCore();
                TrackerState next = CopyState();
                if (next.Medicines.RemoveAll(medicine => medicine.Id == id) == 0)
                {
                    return;
                }

                if (next.LastRecordedId == id)
                {
                    next.LastRecordedId = null;
                }

                Commit(next);
            }
        }

        private TrackerState CreateInitialState()
        {
            return new TrackerState
            {
                Version = FileVersion,
                Day = TodayKey(),
                Medicines = new List<Medicine>
                {
                    CreatePreset("维生素 C", 2, 1m, "片", "早", "晚"),
                    CreatePreset("维生素 D3", 1, 1m, "粒", "早"),
                    CreatePreset("复合维生素", 1, 1m, "片", "随时"),
                    CreatePreset("钙片", 1, 2m, "片", "晚")
                }
            };
        }

        private static Medicine CreatePreset(string name, int dailyTarget, decimal? amount = null,
            string unit = null, params string[] periods)
        {
            return new Medicine
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                DailyTarget = dailyTarget,
                Amount = amount,
                Unit = amount.HasValue ? unit : null,
                Periods = periods ?? new string[0]
            };
        }

        private string TodayKey()
        {
            return localNow().Date.ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        private bool RefreshDayCore()
        {
            string today = TodayKey();
            if (state.Day == today)
            {
                return false;
            }

            TrackerState next = CopyState();
            next.Day = today;
            next.LastRecordedId = null;
            foreach (Medicine medicine in next.Medicines)
            {
                medicine.TodayCount = 0;
            }

            Commit(next);
            return true;
        }

        private TrackerState Load()
        {
            try
            {
                using (FileStream stream = File.OpenRead(filePath))
                {
                    TrackerState loaded = (TrackerState)serializer.ReadObject(stream);
                    ValidateState(loaded);
                    return loaded;
                }
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (SerializationException exception)
            {
                throw new InvalidDataException("无法读取服药记录。文件格式无效：" + filePath, exception);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("服药记录中有无效的数据：" + filePath + "。" + exception.Message,
                    exception);
            }
        }

        private void Commit(TrackerState next)
        {
            string tempPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    serializer.WriteObject(stream, next);
                    stream.Flush(true);
                }

                if (File.Exists(filePath))
                {
                    File.Replace(tempPath, filePath, null);
                }
                else
                {
                    File.Move(tempPath, filePath);
                }

                state = next;
            }
            finally
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException)
                {
                    // Failure to remove the temporary file must preserve the original write error.
                }
                catch (UnauthorizedAccessException)
                {
                    // The destination remains unaffected by a temporary file left behind.
                }
            }
        }

        private static void ValidateState(TrackerState loaded)
        {
            DateTime date;
            if (loaded == null || loaded.Version != FileVersion || loaded.Medicines == null ||
                !DateTime.TryParseExact(loaded.Day, DateFormat, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out date))
            {
                throw new ArgumentException("文件版本、日期或药品列表无效。");
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (Medicine medicine in loaded.Medicines)
            {
                if (medicine == null)
                {
                    throw new ArgumentException("药品记录为空。");
                }

                medicine.Periods = medicine.Periods ?? new string[0];
                ValidateMedicine(medicine);
                if (!ids.Add(medicine.Id))
                {
                    throw new ArgumentException("药品编号重复。");
                }
            }

            if (loaded.LastRecordedId != null)
            {
                Medicine last = FindMedicine(loaded, loaded.LastRecordedId);
                if (last == null || last.TodayCount == 0)
                {
                    throw new ArgumentException("待撤销的记录无效。");
                }
            }
        }

        private static void ValidateMedicine(Medicine medicine)
        {
            if (string.IsNullOrWhiteSpace(medicine.Id) || string.IsNullOrWhiteSpace(medicine.Name))
            {
                throw new ArgumentException("请填写药名。");
            }

            if (medicine.DailyTarget < 1)
            {
                throw new ArgumentException("每天次数必须是大于零的整数。");
            }

            if (medicine.TodayCount < 0)
            {
                throw new ArgumentException("今天已吃次数不能小于零。");
            }

            if (medicine.Amount.HasValue)
            {
                if (medicine.Amount.Value <= 0)
                {
                    throw new ArgumentException("每次用量必须大于零。");
                }

                if (medicine.Unit != "片" && medicine.Unit != "粒")
                {
                    throw new ArgumentException("每次用量的单位请选择「片」或「粒」。");
                }
            }
            else if (!string.IsNullOrEmpty(medicine.Unit))
            {
                throw new ArgumentException("填写每次用量后才能设置单位。");
            }

            if (medicine.Periods.Any(period => !ValidPeriods.Contains(period)))
            {
                throw new ArgumentException("服用时段只能选「早」「中」「晚」或「随时」。");
            }

            if (medicine.Periods.Distinct().Count() != medicine.Periods.Length)
            {
                throw new ArgumentException("同一个服用时段只能选一次。");
            }

            if (medicine.Periods.Contains("随时") && medicine.Periods.Length > 1)
            {
                throw new ArgumentException("「随时」和具体时段只能选一种。");
            }
        }

        private TrackerState CopyState()
        {
            return new TrackerState
            {
                Version = state.Version,
                Day = state.Day,
                LastRecordedId = state.LastRecordedId,
                Medicines = state.Medicines.Select(CopyMedicine).ToList()
            };
        }

        private static Medicine FindMedicine(TrackerState source, string id)
        {
            return id == null ? null : source.Medicines.Find(medicine => medicine.Id == id);
        }

        private static Medicine CopyMedicine(Medicine source)
        {
            return new Medicine
            {
                Id = source.Id,
                Name = source.Name,
                DailyTarget = source.DailyTarget,
                TodayCount = source.TodayCount,
                Amount = source.Amount,
                Unit = source.Unit,
                Periods = (string[])source.Periods.Clone()
            };
        }

        [DataContract]
        private sealed class TrackerState
        {
            [DataMember(Name = "version", IsRequired = true)]
            public int Version { get; set; }

            [DataMember(Name = "day", IsRequired = true)]
            public string Day { get; set; }

            [DataMember(Name = "medicines", IsRequired = true)]
            public List<Medicine> Medicines { get; set; }

            [DataMember(Name = "lastRecordedId", EmitDefaultValue = false)]
            public string LastRecordedId { get; set; }
        }
    }
}
