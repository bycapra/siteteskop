# Genel kurul (Governance, 2. bölüm) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Yönetici genel kurulu çağrıdan tutanağa kadar yürütür: malik listesi, yeter sayı, salonda verilen oylar, önerilen sonuç ve üç PDF.

**Architecture:** `Siteteskop.Modules.Governance` içinde yeni varlıklar. Hesap saf sınıfta (`AssemblyMath`), malik listesi saf kurucuda (`AssemblyRoster`), belge içeriği saf kurucuda (`AssemblyDocuments`) durur; `AssemblyService` bunları kilit altında çalıştırır. Oy uygulamadan verilmez.

**Tech Stack:** .NET 10 Minimal API, EF Core/PostgreSQL, FluentValidation, QuestPDF (`Shared/Reports`), xUnit + Testcontainers; React + MUI + TanStack Query.

**Spec:** `docs/superpowers/specs/2026-12-26-anket-genel-kurul-design.md` ("Genel kurul", "Yetkiler", "Mimari", "Testler")

## Global Constraints

- Modül yalnız `Siteteskop.Shared`'a başvurur. Tablolar: `assemblies`, `assembly_agenda_items`, `assembly_owners`, `assembly_units`, `assembly_attendances`, `assembly_votes`, `assembly_events`. Tekil indeksler `is_deleted = false` süzgeçli.
- Migration `AddAssemblies`; elle FK (`Restrict`): `site_id → sites` (7 tablo), `assembly_units.unit_id → units`.
- Yönetim `SiteManagement`, belgeler `SiteFinance`, okuma `SiteMember`. Görünmeyen toplantı 404 "Toplantı bulunamadı."
- Yazmalar `pg_advisory_xact_lock(0x41534D, siteId hash)` altında; durum kilit içinde denetlenir.
- İkinci toplantı ilkinden 7–15 takvim günü sonra (UTC+3); değilse 400 `secondAt`. İlk toplantıya 15 günden az kalması yalnız uyarıdır.
- Çağrı ekranı ve PDF'i: uygulamadaki çağrı yasal tebliğ değildir. Tutanak: noter onaylı karar defterinin yerine geçmez.
- `dotnet build` 0 uyarı, lint'te yeni uyarı yok. Commit en sonda atılır.

## Spec'in açık bıraktığı yerlerde kararlar

1. `AssemblyOwner.UserId` yerine `UserIds uuid[]`: ortak maliklerde birden çok kullanıcı var, "Kayıtlardan yenile" kümeyi bununla tanır.
2. Maliki bilinmeyen bölüm adsız, ayrı bir malik sayılır (toplam oya ve malik sayısına girer). Toplantı açıkken yalnız adsız malikin adı yazılabilir; liste başka türlü değişmez.
3. Sakin kaydı olan bölümün maliki elle değiştirilmez (400); düzeltme sakin kaydında yapılır.
4. Vekil sınırı aşılırsa katılım kaydedilmez (400). Vekil listedeki bir malikse kendisi toplantıda olmalıdır. Adı yazılan vekil listedeki tek bir malikle aynı ada sahipse o malik sayılır.
5. Yeter sayı yokken oy kaydı engellenmez, uyarı gösterilir ve tutanağa yazılır (yönetim planı farklı olabilir). Arsa payı eksikse ve kişi sayısı yetiyorsa yeter sayı "Hesaplanamıyor"dur; ikinci toplantıya bırakmak yine mümkündür.
6. "Oya katılamaz" işaretli malik, spec'teki tanıma uyularak katılan oyların içinde kalır (paydadan düşülmez).
7. Oy isteği katılan her maliki tek tek taşır; küme katılımla uyuşmazsa 409. Böylece sonradan gelen malik fark edilmeden "Kabul" sayılmaz.
8. Katılım değişince maddenin oyları silinmez, `SavedAt` boşalır: madde "yeniden kaydedilmeli" olur.
9. Düzeltmeye açılan (bir kez tamamlanmış) toplantı iptal edilemez.
10. Geçmiş için `AssemblyEvent` tablosu; divan için `PUT {id}/board`; canlı öneri için `POST {id}/agenda/{itemId}/preview`.
11. Liste sakin kayıtlarından farklılaşınca `rosterOutdated` döner; ekran yenilemeyi önerir.

## Review Focus

1. Kapıda iki cihazdan aynı anda katılım işaretlenir → iki kayıt da kalır (`Attendance_changes_are_merged`).
2. Oylama ekranı açıkken yeni malik gelir → kayıt 409 olur (`Votes_must_match_attendance`).
3. Vekil veren malik salona gelir ya da vekil malik ayrılır → tutarsız vekâlet kalmaz (`Proxy_must_be_present`).
4. Dairesi satılan malik → başlamış toplantının listesi değişmez (`Started_list_is_frozen`).
5. Kiracı ve malik, tamamlanan toplantıda ad görmez (`Members_see_decisions_without_names`).

---

### Task 1: `AssemblyMath`

**Files:** Create `Domain/Assemblies.cs`, `Application/LandShare.cs`, `Application/AssemblyMath.cs`; Test `AssemblyMathTests.cs`

**Interfaces — Produces:**
- `readonly record struct LandShare(BigInteger Numerator, BigInteger Denominator)`: `+`, `CompareTo`, `IsMoreThanHalfOf(total)`, `Percent`, `ToString()` "12/1000"
- `record MathOwner(Guid Id, string Name, int Units, LandShare? Share)`
- `class AssemblyMath(IReadOnlyCollection<MathOwner> owners)`: `TotalVotes`, `TotalOwners`, `TotalShare`, `VotesOf(id)`, `Present(ids) → Presence(Owners, Votes, Share)`, `bool? HasFirstQuorum(ids)`, `bool? Suggest(type, attending, yes)`, `Guid[] / string? ProxyViolation(proxies)`

- [ ] Testler: `Votes_are_capped_at_one_third` (tek bölüm 1; 3'te 2 → 1; 30'da 15 → 10; 2 bölümlü sitede 2 → 1), `Exact_half_is_not_quorum` (sayı ve pay ayrı ayrı), `Owner_with_many_units_counts_once`, `Different_denominators_add_exactly` (1/3 + 1/6 = 1/2 yetmez), `Missing_share_makes_quorum_unknown` (kişi sayısı yetmiyorsa false), `Ordinary_needs_more_than_half_of_attending_votes`, `Majority_counts_all_owners`, `Four_fifths_and_unanimity`, `Proxy_limit_at_40_and_41_units`, `Proxy_names_match_ignoring_case_and_spaces`
- [ ] Kırmızıyı gör, uygula, yeşili gör.

### Task 2: Kayıtlar, malik listesi, akış, uçlar

**Files:** Create `Infrastructure/AssemblyConfigurations.cs`, `Application/{AssemblyContracts,AssemblyRoster,AssemblyService,AssemblyUnitDeletionGuard}.cs`, migration; Modify `GovernanceModule.cs`; Test `AssemblyTests.cs`

**Interfaces — Produces** (`/api/assemblies`): `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}`, `PUT /{id}/owners` `{units:[{unitId, ownerId?, name?}]}`, `POST /{id}/owners/refresh`, `POST /{id}/call|start|adjourn|complete`, `POST /{id}/reopen|cancel` `{reason}`, `PUT /{id}/board`, `PUT /{id}/attendance` `{changes:[{ownerId, kind?, proxyOwnerId?, proxyName?}]}`, `POST /{id}/agenda/{itemId}/preview`, `PUT /{id}/agenda/{itemId}/votes`.

- [ ] Testler: liste kurma ve birleştirme, elle ad ve sonraki toplantıya önerme, yenileme, tarih kuralları, taslak görünürlüğü, çağrı görünürlüğü, ikinci toplantı akışı, oy + öneri + farklı sonuçta not, tamamlama koşulu, düzeltmeye açma, iptal, bölüm silme 409, site yalıtımı, rol yetkileri ve Review Focus testleri.
- [ ] Kırmızıyı gör, uygula, migration oluştur, yeşili gör.

### Task 3: PDF belgeleri

**Files:** Create `Application/AssemblyDocuments.cs`; Modify `Shared/Reports/{ReportModel,PdfReportRenderer,XlsxReportRenderer}.cs` (`ReportParagraph`, `ReportTable.RowHeight`); Test `AssemblyDocumentTests.cs`

**Interfaces — Produces:** `GET /{id}/documents/{call|attendance|minutes}` (`attendance` için `?round=`).

- [ ] Testler: çağrı içeriği ve uyarısı; hazirun satırları; tutanakta karşı oy nedeni, not, "ilk toplantı yapılamadı", defter notu; muhasebe indirir, malik 403.
- [ ] Kırmızı → yeşil; PDF'leri gözle denetle.

### Task 4: Ön yüz

**Files:** Create `frontend/src/modules/assemblies/*`; Modify `types.ts`, `tr.ts`, `invalidate.ts`, `App.tsx`, `AppLayout.tsx`.

- [ ] `/genel-kurul` listesi ve formu; `/genel-kurul/:id` sekmeleri **Gündem**, **Malikler**, **Katılım**, **Geçmiş**; oy penceresi; belgeler menüsü. Telefon genişliğinde kullanılabilir.
- [ ] build, lint, tarayıcıda uçtan uca deneme (masaüstü ve telefon).

### Task 5: Kılavuz ve belgeler

- [ ] `16-genel-kurul.md`; SSS `17-…`; README tabloları, rol tablosu, sözlük, AGENTS.md, backend/README.md, README.md. Tam test paketi, inceleme, commit.
