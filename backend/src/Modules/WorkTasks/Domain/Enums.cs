namespace Siteteskop.Modules.WorkTasks.Domain;

/// <summary>Görev türü: takvime bağlı, aralığa bağlı (son yapılıştan N gün sonra) ya da tek seferlik.</summary>
public enum WorkTaskKind { Calendar, Interval, OneOff }

/// <summary>Takvime bağlı görevin sıklığı.</summary>
public enum ScheduleFrequency { Daily, Weekly, Monthly }

/// <summary>Bir işin kaydı: yapıldı ya da atlandı (tek seferlikte iptal).</summary>
public enum WorkTaskRecordKind { Done, Skipped }

/// <summary>
/// Hesaplanan iş durumu. Takvimde günü geçmiş ve kaydı olmayan iş <see cref="Missed"/>; aralık ve tek seferlik
/// görevde vadesi geçmiş iş <see cref="Overdue"/>.
/// </summary>
public enum OccurrenceStatus { Pending, Done, Late, Skipped, Missed, Overdue, Cancelled }
