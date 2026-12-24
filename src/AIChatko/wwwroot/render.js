export function node(tag, text, cls = '') {
    const item = document.createElement(tag)
    item.className = cls
    if (text != null) item.textContent = text
    return item
}

// No HTML parser or URL expansion. Unsupported syntax stays literal.
export function message(m) {
    const article = node('article', null, m.from === 'Owner' ? 'mine' : '')
    const title = m.from + (m.to ? ' → ' + m.to : '')
    article.append(node('b', title), node('small', new Date(m.sentAt).toLocaleString()))
    const literal = () => {
        while (article.childElementCount > 2) article.lastElementChild.remove()
        article.append(node('div', m.text))
        return article
    }
    const lines = m.text.split('\n', 101)
    if (lines.length > 100 || !/[*\x60]|^(?:~~~|- )/m.test(m.text)) return literal()
    let list, code, count = 2
    for (const line of lines) {
        // Reserve a row and a possible list wrapper or blank-line break.
        if ((count += 2) > 500) return literal()
        if (line.startsWith('~~~') || line.startsWith('\x60\x60\x60')) {
            if (code) code = null
            else { code = node('pre',''); article.append(code) }
            list = null
            continue
        }
        if (code) { code.append(line + '\n'); continue }
        const bullet = /^[-*] /.test(line)
        if (!bullet) list = null
        else if (!list) { list = node('ul'); article.append(list) }
        const row = node(bullet ? 'li' : 'div')
        const text = bullet ? line.slice(2) : line
        for (const part of text.split(/(\*\*[^*\n]+\*\*|\*[^*\n]+\*|\x60[^\x60\n]+\x60)/g)) {
            if (++count > 500) return literal()
            if (part.startsWith('**') && part.endsWith('**') && part.length > 4)
                row.append(node('strong', part.slice(2,-2)))
            else if (part.length > 2 && part.at(-1) === part[0] && ['*','\x60'].includes(part[0]))
                row.append(node(part[0] === '*' ? 'em' : 'code', part.slice(1,-1)))
            else row.append(part)
        }
        if (!line) row.append(node('br'))
        ;(list || article).append(row)
    }
    return article
}

export function participant(person, action, card = node('section')) {
    const info = node('div')
    const state = person.active ? 'Active' : person.revoked ? 'Revoked' : 'Expired'
    info.append(node('b', person.name), node('small', person.product + ' · ' + state),
        node('small', 'Expiry ' + new Date(person.expiresAt).toLocaleString()),
        node('div', '≈ ' + person.estimatedTokens.toLocaleString() + ' tokens · estimated'))
    const u = person.usage || {}
    const pct = u.contextSize ? 100 * u.contextUsed / u.contextSize : null
    const warn = pct >= 80
    info.append(node('div', pct === null ? 'Context not available' :
        (warn ? '⚠ ' : '') + 'Context ' + u.contextUsed + ' / ' + u.contextSize +
        ' (' + Math.floor(pct * 10) / 10 + '%) · reported', warn ? 'warning' : ''))
    const details = card.querySelector('details') || node('details')
    const button = card.querySelector('button') || node('button')
    const metrics = node('div')
    if (!card.firstChild) {
        details.append(node('summary','Usage details'), metrics)
        card.append(info, details, button)
    } else {
        card.firstChild.replaceWith(info)
        details.lastChild.replaceWith(metrics)
    }
    for (const [label, value] of [['Input tokens',u.inputTokens],['Output tokens',u.outputTokens],
        ['Tokens/s',u.tokensPerSecond],['Session cost (USD)',u.sessionCostUsd],['Plan used (%)',u.planUsedPercent]])
        metrics.append(node('small', label + ' · ' + (value == null ? 'not available' : value + ' · reported')))
    if (person.reportedAt) metrics.append(node('small','Reported ' + new Date(person.reportedAt).toLocaleString()))
    button.textContent = person.active ? 'Revoke…' : 'Renew link'
    button.onclick = action
    return card
}
