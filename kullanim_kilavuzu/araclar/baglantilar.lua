-- Bölümler arası Markdown bağlantılarını tek Word belgesine uyarlar:
-- "05-aidat.md#detay" -> "#detay" (belge içi), "05-aidat.md" / "README.md" -> düz metin.
function Link(el)
  local target = el.target
  if target:match('^%a+://') or target:match('^mailto:') then return el end
  local anchor = target:match('%.md(#.+)$')
  if anchor then
    el.target = anchor
    return el
  end
  if target:match('%.md$') then return el.content end
  return el
end
