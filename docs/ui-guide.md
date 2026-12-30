# VCT Score UI Guide

Shared design system for public (`_Layout.cshtml`) and admin (`Admin_layout.cshtml`) views. Light theme is default; dark theme activates on `html[data-theme="dark"]` (and `data-bs-theme="dark"`).

## Rules
- Put page-specific CSS in `BaoCaoDACS/wwwroot/css/pages/<page>.css` and load it via `@section Styles` with `asp-append-version="true"`.
- Use `--ui-*` tokens only in page CSS; never hardcode hex/rgb colors.
- Never use `!important` or inline `<style>` / `style="..."` attributes in views.
- Competition corners must always include text ("Xanh" / "Đỏ"), never color alone.
- Keep one primary action per view, sentence-case headings, and no uppercase headings.
- Optional full-width public hero uses `@section Hero`. Bootstrap `card`, `table`, `btn`, `form-control`, `form-select`, `badge`, `alert`, `breadcrumb`, `pagination`, `modal`, `accordion`, `list-group`, `dropdown`, and `select[data-vct-select]` are pre-styled.

## Tokens (`wwwroot/css/tokens.css`)
- **Surfaces & text:** `--ui-bg`, `--ui-surface`, `--ui-surface-2`, `--ui-text`, `--ui-muted`, `--ui-border`
- **Brand & actions:** `--ui-primary`, `--ui-primary-hover`, `--ui-on-primary`, `--ui-primary-soft`, `--ui-accent`, `--ui-on-accent`, `--ui-accent-soft`, `--ui-danger`, `--ui-danger-hover`, `--ui-on-danger`
- **Corners:** `--ui-corner-blue`, `--ui-corner-red`, `--ui-on-corner`, `--ui-corner-blue-bg`, `--ui-corner-blue-text`, `--ui-corner-red-bg`, `--ui-corner-red-text`
- **Statuses (bg/text/border):** `--ui-success-*`, `--ui-warning-*`, `--ui-danger-*`, `--ui-info-*`, `--ui-neutral-*`
- **Spacing & radii:** `--ui-space-1|2|3|4|5|6|8|10|12|16` (4px scale), `--ui-radius-sm` (8px), `--ui-radius-md` (12px), `--ui-radius-lg` (16px), `--ui-radius-pill`
- **Type, shadows, layers, motion:** `--ui-font-sans`, `--ui-text-xs|sm|base|lg|xl|2xl|3xl`, `--ui-leading-tight|normal|relaxed`, `--ui-shadow-sm|md`, `--ui-focus-ring`, `--ui-backdrop`, `--ui-z-base|dropdown|sticky|overlay|drawer|modal|toast`, `--ui-duration-fast|base|slow`, `--ui-ease`, `--ui-header-h`, `--ui-sidebar-w`, `--ui-container-public`, `--ui-container-admin`

## Components (`wwwroot/css/components.css`, `motion.css`)

### Page Header & Breadcrumb
```html
<nav aria-label="Đường dẫn"><ol class="ui-breadcrumb">
  <li class="ui-breadcrumb__item"><a href="/">Trang chủ</a></li>
  <li class="ui-breadcrumb__item" aria-current="page">Giải đấu</li>
</ol></nav>
<div class="ui-page-header">
  <div class="ui-page-header__copy">
    <p class="ui-page-header__kicker">Mùa giải 2026</p>
    <h1 class="ui-page-header__title">Danh sách giải đấu</h1>
    <p class="ui-page-header__subtitle">Theo dõi lịch thi đấu và kết quả cập nhật.</p>
  </div>
  <div class="ui-page-header__actions"><a class="vct-btn vct-btn--primary" href="#">Tạo mới</a></div>
</div>
```

### Buttons & Icon Actions
Variants: `.vct-btn--primary`, `--ghost`, `--gold`, `--danger`, `--sm`; icon actions: `.vct-icon-btn--view|edit|delete` (min 40px target).
```html
<div class="vct-actions">
  <button type="button" class="vct-btn vct-btn--primary">Lưu thay đổi</button>
  <button type="button" class="vct-btn vct-btn--ghost">Hủy</button>
  <button type="button" class="vct-btn vct-btn--danger vct-btn--sm">Xóa</button>
  <a class="vct-icon-btn vct-icon-btn--edit" href="#" aria-label="Chỉnh sửa"><i class="bi bi-pencil" aria-hidden="true"></i></a>
</div>
```

### Panel, Stat Tile & Empty State
```html
<section class="vct-panel">
  <div class="vct-panel__header"><h3>Tổng quan</h3></div>
  <div class="vct-panel__body">Nội dung chính</div>
  <div class="vct-panel__footer"><span class="vct-text-muted">Cập nhật hôm nay</span></div>
</section>
```
```html
<div class="ui-stat">
  <div class="ui-stat__head"><span class="ui-stat__label">Trận đấu</span><span class="ui-stat__icon"><i class="bi bi-trophy" aria-hidden="true"></i></span></div>
  <div class="ui-stat__value">128</div>
  <div class="ui-stat__meta">12 trận đang diễn ra</div>
</div>
```
```html
<div class="ui-empty">
  <div class="ui-empty__icon"><i class="bi bi-inbox" aria-hidden="true"></i></div>
  <h3 class="ui-empty__title">Chưa có dữ liệu</h3>
  <p class="ui-empty__text">Không tìm thấy trận đấu phù hợp bộ lọc hiện tại.</p>
  <div class="ui-empty__action"><a class="vct-btn vct-btn--ghost" href="#">Đặt lại bộ lọc</a></div>
</div>
```

### Toolbar, Filter Tabs & Underline Tabs
```html
<div class="ui-toolbar">
  <div class="ui-toolbar__search"><input class="form-control" type="search" placeholder="Tìm kiếm..." /></div>
  <div class="ui-toolbar__filters"><div class="ui-filter-tabs">
    <button type="button" class="ui-filter-tabs__item is-active" aria-pressed="true">Tất cả</button>
    <button type="button" class="ui-filter-tabs__item" aria-pressed="false">Đang diễn ra</button>
  </div></div>
  <div class="ui-toolbar__actions"><a class="vct-btn vct-btn--primary" href="#">Thêm</a></div>
</div>
```
```html
<div class="ui-tabs" role="tablist">
  <button type="button" class="ui-tabs__item is-active" role="tab" aria-selected="true">Đối kháng</button>
  <button type="button" class="ui-tabs__item" role="tab" aria-selected="false">Quyền thuật</button>
</div>
```

### Table & Form Field
```html
<div class="ui-table-wrap"><table class="ui-table">
  <thead><tr><th>Võ sinh</th><th class="ui-num">Điểm</th><th>Trạng thái</th></tr></thead>
  <tbody><tr><td>Nguyễn Văn A</td><td class="ui-num">9.25</td><td><span class="ui-status ui-status--done"><span class="ui-status__dot"></span>Hoàn tất</span></td></tr></tbody>
</table></div>
```
```html
<div class="ui-field">
  <label for="fName" class="ui-label">Họ và tên <span class="ui-required" aria-hidden="true">*</span></label>
  <input id="fName" class="ui-input" type="text" required />
  <span class="ui-help">Nhập theo giấy tờ tùy thân.</span>
  <span class="ui-error">Vui lòng nhập họ và tên.</span>
</div>
```

### Status Pills & Match Row
Status variants: `ui-status--live`, `--upcoming`, `--done`, `--cancelled`, `--pending`, `--paid`.
```html
<span class="ui-status ui-status--live"><span class="ui-status__dot" aria-hidden="true"></span>Trực tiếp</span>
<span class="ui-status ui-status--pending">Chờ duyệt</span>
<span class="ui-status ui-status--paid">Đã thanh toán</span>
```
```html
<article class="ui-match">
  <div class="ui-match__meta"><span class="ui-match__time">09:30</span><span>Vòng 1 · Sàn A</span></div>
  <div class="ui-match__competitors">
    <div class="ui-match__side ui-match__side--blue ui-match__side--winner">
      <span class="ui-corner ui-corner--blue">Xanh</span><span class="ui-match__name">Trần Minh B</span>
      <i class="bi bi-trophy-fill ui-match__winner-icon" aria-label="Thắng"></i><span class="ui-match__score">14</span>
    </div>
    <div class="ui-match__side ui-match__side--red">
      <span class="ui-corner ui-corner--red">Đỏ</span><span class="ui-match__name">Lê Hoàng C</span><span class="ui-match__score">11</span>
    </div>
  </div>
  <div class="ui-match__actions"><span class="ui-status ui-status--done">Kết thúc</span></div>
</article>
```

### Motion (`wwwroot/css/motion.css`)
- Use `.ui-enter` on hero elements (optional stagger via page CSS `--i: 0|1|2`).
- Use `.ui-reveal` for scroll reveals; it only hides when `html.js-motion` is set, and reveals on `.is-visible`.
- Reduced motion (`prefers-reduced-motion: reduce`) disables animations; print reveals all content.
