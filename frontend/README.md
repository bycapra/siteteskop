# Siteteskop — Frontend

Vite + React + TypeScript + MUI. Backend ile yalnızca HTTP API (`/api/...`) üzerinden konuşur.

```bash
npm install
npm run dev      # http://localhost:5173  (/api -> http://localhost:5080 proxy)
npm run build    # tsc + vite build
npm run lint
```

`VITE_API_URL` tanımlıysa istekler doğrudan o adrese gider (bkz. `.env.example`); boşsa Vite proxy kullanılır.
Geliştirme girişi: `admin@siteteskop.local` / `Admin12345`.

## Yapı

```
src/app              tema, router, providerlar
src/shared           api istemcisi (token + refresh + X-Site-Id), auth, site seçimi, layout, ortak UI
src/modules/<özellik> auth, dashboard, sites, blocks, units, members, users
```

- Access token her isteğe eklenir; 401'de refresh bir kez denenir, olmazsa girişe yönlendirilir.
- `X-Site-Id`, seçili siteden (localStorage) eklenir (`/api/auth|sites|users` hariç).
- Rol bazlı rota koruması `src/app/App.tsx` (`RequireRole`), menü görünürlüğü `AppLayout.tsx`.
- Tema/renk paleti: `src/app/theme.ts` (mavi ana renk `#2563EB`, lacivert kenar menü `#0B1B3F`).
