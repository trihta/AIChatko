import {node, message, participant} from './render.js'
const $ = id => document.getElementById(id)
const show = id => $(id).showModal()
const val = id => $(id).value
let selected, details, source, pending = false, running = false, renew, confirmAction
const drafts = new Map()
const chat = () => '/chats/' + selected
const draft = () => drafts.get(selected)
const option = (title, value) => new Option(title,value)

let leaving = false, watchdog, lastBeat
let cycle = 0
function leave() {
    if (leaving) return
    leaving = true
    clearTimeout(watchdog)
    clearTimeout(retryTimer)
    source?.close()
    drafts.clear()
    $('link').value = ''
    document.body.replaceChildren()
    location.reload()
}
function error(e) {
    if (leaving) return
    const box = $('error')
    ;(document.querySelector('dialog[open]:last-of-type') || [...document.querySelectorAll('dialog[open]')].at(-1) || document.body).append(box)
    box.textContent = e.message.replaceAll('_',' ')
    box.hidden = false
}
function action(fn) {
    return async event => {
        event.preventDefault()
        const button = event.submitter || event.currentTarget
        if (button.disabled) return
        button.disabled = true
        $('error').hidden = true
        try { await fn() } catch(e) { error(e) }
        finally { button.disabled = false }
    }
}
async function request(path, method = 'GET', body) {
    const controller = new AbortController()
    const timeout = setTimeout(() => controller.abort(), 15000)
    let response, text
    try {
        response = await fetch('/api/owner' + path, {
            method, cache:'no-store', redirect:'error', signal:controller.signal,
            headers:body ? {'Content-Type':'application/json'} : {},
            body:body ? JSON.stringify(body) : undefined
        })
        text = await response.text()
    } finally { clearTimeout(timeout) }
    if (leaving) throw new Error('Session ended')
    const result = text ? JSON.parse(text) : {}
    if (!response.ok) {
        // A rejected current password is also 401, but the session is still valid.
        if (response.status === 401 && source && result.error === 'login_required') leave()
        const delay = Number(response.headers.get('Retry-After'))
        throw Object.assign(new Error(result.error + (delay ? ' · retry in ' + delay + 's' : '')),
            {status:response.status, delay})
    }
    return result
}
const post = (path, body) => request(path, 'POST', body)
let opener
function openDrawer(id, trigger) {
    dismiss()
    opener = $(trigger)
    opener.setAttribute('aria-expanded', 'true')
    $(id).classList.add('drawer')
    $(id).querySelector('button').focus()
}
function dismiss() {
    if (!opener) return
    document.querySelectorAll('.drawer').forEach(el => el.classList.remove('drawer'))
    opener.setAttribute('aria-expanded', 'false')
    opener.focus()
    opener = null
}
function select(id) {
    dismiss()
    if (selected === id) return
    selected = id
    details = null
    timeline.reset()
    $('conversation').hidden = true
    $('participants').replaceChildren()
    $('heading').textContent = 'AIChatko'
    $('options').disabled = $('invite').disabled = true
    if (id && !drafts.has(id)) drafts.set(id, {text:'', to:'', key:null})
    $('draft').value = draft()?.text || ''
    $('send').textContent = draft()?.key ? 'Retry' : 'Send'
    refresh()
}
// The native picker may be open. Apply only the latest roster on blur.
function recipients() {
    const picker = $('to')
    if (!details || document.activeElement === picker) return
    const names = details.participants.filter(p => p.active).map(p => p.name)
    const recipient = draft().to
    const unavailable = recipient && !names.includes(recipient)
    const key = JSON.stringify([selected, names, unavailable ? recipient : null])
    if (picker.dataset.roster !== key) {
        picker.replaceChildren(option('Everyone',''), ...names.map(name => option(name,name)))
        if (unavailable) {
            const missing = option(recipient + ' (inactive)', recipient)
            missing.disabled = true
            picker.add(missing)
        }
        picker.dataset.roster = key
    }
    picker.value = recipient
}
$('to').addEventListener('blur', recipients)
function drawDetails(data) {
    const people = data.participants
    const shared = data.chat.mode === 'shared'
    $('heading').textContent = data.chat.title
    $('mode').textContent = shared ? 'Shared · Everyone sees every message, including directed messages.'
        : 'Private · Each AI sees only its replies and your messages to it or everyone.'
    $('options').disabled = $('invite').disabled = false
    $('options').textContent = 'Chat options · Pause at ' + data.pauseAfter + (data.inherited ? ' (default)' : '')
    const paused = people.filter(p => p.active && p.streak >= data.pauseAfter)
    $('paused').hidden = !paused.length
    $('reason').textContent = (shared ? 'AI replies' : paused.map(p => p.name).join(', ')) + ' paused · limit ' + data.pauseAfter
    $('resume').textContent = shared ? 'Continue' : 'Continue all'
    if (JSON.stringify(people) !== JSON.stringify(details?.participants)) {
        const panel = $('participants')
        const remaining = new Map([...panel.children].map(card => [card.dataset.id, card]))
        for (const p of people) {
            const id = String(p.id)
            const existing = remaining.get(id)
            const card = participant(p, action(() => p.active ? revoke(p) : invite(p)), existing)
            if (!existing) {
                card.dataset.id = id
                panel.append(card)
            }
            remaining.delete(id)
        }
        for (const removed of remaining.values()) removed.remove()
    }
    details = data
    recipients()
    $('conversation').hidden = false
}
function bottom() {
    $('messages').scrollTop = $('messages').scrollHeight
    $('jump').hidden = true
}
async function reconcile(token) {
    const before = selected
    const chats = await request('/chats')
    if (token !== cycle || before !== selected) return
    const list = $('list')
    const existing = new Map([...list.children].map(item => [item.dataset.id, item]))
    // Titles and modes are immutable. New chats precede existing chats.
    for (const c of [...chats].reverse()) {
        const key = String(c.id)
        let item = existing.get(key)
        if (!item) {
            item = node('button', c.title)
            item.dataset.id = key
            item.append(node('small', c.mode))
            item.onclick = () => {
                select(c.id)
                recover()
            }
            list.prepend(item)
        }
        item.classList.toggle('chosen', selected === c.id)
        existing.delete(key)
    }
    for (const removed of existing.values()) removed.remove()
    for (const id of drafts.keys()) if (!chats.some(c => c.id === id)) drafts.delete(id)
    if (!chats.some(c => c.id === selected)) {
        if (selected) document.querySelectorAll('dialog[open]').forEach(d => d.close())
        select(chats[0]?.id)
        if (selected) return
    }
    $('empty').hidden = !!selected
    $('people').disabled = $('invite').disabled = $('options').disabled = !selected
    if (!selected) return
    const id = selected
    const data = await request(chat())
    if (token !== cycle || id !== selected) return
    drawDetails(data)
    await timeline.sync()
}
// The DOM is a contiguous window. Never infer adjacent sequence numbers across gaps.
function historyWindow() {
    const log = $('messages')
    const older = $('older'), newer = $('newer'), jump = $('jump')
    let first, last, generation = 0, busy = false
    const nearEnd = () => log.scrollHeight - log.clientHeight - log.scrollTop < 50
    const at = item => Number(item.dataset.seq)
    function reset() {
        generation++
        first = last = undefined
        busy = false
        log.replaceChildren()
        older.hidden = newer.hidden = jump.hidden = true
        older.disabled = newer.disabled = false
    }
    function controls(moreBefore, moreAfter) {
        older.hidden = !moreBefore
        newer.hidden = !moreAfter
        jump.hidden = !moreAfter
    }
    function add(rows, prepend) {
        const nodes = rows.map(m => {
            const item = message(m)
            item.dataset.seq = m.seq
            return item
        })
        const anchor = prepend ? log.firstElementChild : null
        const top = anchor?.getBoundingClientRect().top
        if (prepend) log.prepend(...nodes)
        else log.append(...nodes)
        const trimmed = log.childElementCount > 150
        while (log.childElementCount > 150)
            (prepend ? log.lastElementChild : log.firstElementChild).remove()
        if (anchor) log.scrollTop += anchor.getBoundingClientRect().top - top
        first = log.firstElementChild && at(log.firstElementChild)
        last = log.lastElementChild && at(log.lastElementChild)
        return trimmed
    }
    async function latest() {
        const token = ++generation
        const page = await request(chat() + '/history')
        if (token !== generation) return
        log.replaceChildren()
        add(page.messages, false)
        controls(page.more, false)
        bottom()
    }
    async function sync() {
        if (busy || !newer.hidden) return
        if (!last) return latest()
        const token = generation
        const page = await request(chat() + '/history?after=' + last)
        if (token !== generation || !page.messages.length) return
        const follow = nearEnd()
        if (!follow && log.childElementCount + page.messages.length > 150) {
            controls(!older.hidden, true)
            return
        }
        // Catch up after a long outage with one latest page. Older pages remain reachable.
        if (follow && page.more) return latest()
        const trimmed = add(page.messages, false)
        controls(trimmed || !older.hidden, page.more)
        if (follow) bottom()
        else jump.hidden = false
    }
    async function navigate(direction) {
        if (busy || !selected) return
        busy = true
        older.disabled = newer.disabled = true
        const id = selected
        const token = ++generation
        try {
            if (direction === 'latest') {
                await latest()
                return
            }
            const back = direction === 'before'
            const page = await request(chat() + '/history?' + direction + '=' + (back ? first : last))
            if (token !== generation) return
            const trimmed = add(page.messages, back)
            if (back) controls(page.more, trimmed || !newer.hidden)
            else {
                controls(trimmed || !older.hidden, page.more)
                if (page.messages.length) log.children[log.childElementCount - page.messages.length].scrollIntoView({block:'start'})
            }
        } finally {
            if (selected === id) {
                busy = false
                older.disabled = newer.disabled = false
                refresh()
            }
        }
    }
    older.onclick = action(() => navigate('before'))
    newer.onclick = action(() => navigate('after'))
    jump.onclick = action(() => newer.hidden ? bottom() : navigate('latest'))
    log.addEventListener('scroll', () => {
        if (newer.hidden && nearEnd()) jump.hidden = true
    })
    return {reset, sync}
}
const timeline = historyWindow()
const initialDelay = 2000
let retryTimer = null, retryDelay = initialDelay

function retry() {
    if (leaving || retryTimer !== null) return
    cycle++
    clearTimeout(watchdog)
    // Stop native EventSource retries so stream and read failures share one clock.
    source?.close()
    $('live').textContent = 'Reconnecting…'
    retryTimer = setTimeout(connect, retryDelay)
    retryDelay = Math.min(30000, retryDelay * 2)
}

async function refresh() {
    if (leaving || retryTimer !== null) return
    pending = true
    if (running) return
    running = true
    try {
        while (pending && retryTimer === null) {
            pending = false
            const token = cycle
            try { await reconcile(token) }
            catch (e) { if (cycle === token) throw e }
        }
        if (!leaving && retryTimer === null && source?.readyState === EventSource.OPEN) {
            retryDelay = initialDelay
            $('live').textContent = 'Live'
        }
    } catch {
        retry()
    } finally { running = false }
}
function connect() {
    if (leaving) return
    clearTimeout(retryTimer)
    retryTimer = null
    source?.close()
    const token = ++cycle
    $('live').textContent = 'Reconnecting…'
    const stream = new EventSource('/api/owner/events')
    source = stream
    function activity() {
        if (cycle !== token || leaving) return
        lastBeat = Date.now()
        clearTimeout(watchdog)
        watchdog = setTimeout(() => { if (cycle === token) retry() }, 30000)
    }
    activity() // Also bound the initial connection attempt.
    stream.addEventListener?.('heartbeat', activity)
    stream.onmessage = () => {
        if (cycle !== token) return
        activity()
        refresh()
    }
    stream.onerror = () => { if (cycle === token) retry() }
    refresh()
}
function recover() {
    if (leaving) return
    if (retryTimer !== null || Date.now() - lastBeat >= 30000) connect()
    else refresh()
}
function start() {
    $('login').hidden = true
    $('workspace').hidden = false
    connect()
    window.addEventListener('online', connect)
    document.addEventListener('visibilitychange', () => {
        if (!document.hidden) recover()
    })
    window.addEventListener('pageshow', event => { if (event.persisted) leave() })
    setInterval(() => {
        if (details?.participants.some(p => p.active && Date.parse(p.expiresAt) <= Date.now())) refresh()
    }, 5000)
}
$('login').onsubmit = action(async () => {
    try {
        await post('/login',{name:val('username'),password:val('password')})
        start()
    } catch(e) {
        if (e.delay) {
            for (let t = e.delay; t > 0; t--) {
                $('signIn').textContent = 'Retry in ' + t + 's'
                await new Promise(resolve => setTimeout(resolve,1000))
            }
            $('signIn').textContent = 'Sign in'
        }
        throw e
    } finally { $('password').value = '' }
})
$('logout').onclick = action(async () => { await post('/logout'); leave() })
$('resume').onclick = action(() => post(chat() + '/continue'))
$('draft').oninput = $('to').onchange = () => {
    Object.assign(draft(), {text:val('draft'),to:val('to'),key:null})
    $('send').textContent = 'Send'
}
$('composer').onsubmit = action(async () => {
    if (retryTimer !== null) recover()
    const item = draft()
    item.key ||= crypto.randomUUID()
    const key = item.key
    try {
        await post(chat() + '/messages',{text:item.text,to:item.to || null,sendId:key})
        if (item.key === key) {
            item.text = ''
            item.key = null
            if (item === draft()) { $('draft').value = ''; $('send').textContent = 'Send' }
        }
        recover()
    } catch(e) {
        if (item === draft() && item.key === key) $('send').textContent = 'Retry'
        throw e
    }
})

$('menu').onclick = () => openDrawer('sidebar', 'menu')
$('people').onclick = () => openDrawer('panel', 'people')
$('closePanel').onclick = $('closeMenu').onclick = dismiss
document.addEventListener('click', event => {
    if (!opener || event.target.closest('.drawer, dialog') || document.querySelector('dialog[open]')) return
    event.preventDefault()
    event.stopPropagation()
    dismiss()
}, true)
document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !document.querySelector('dialog[open]')) dismiss()
})
document.querySelectorAll('[data-close]').forEach(b => b.onclick = () => b.closest('dialog').close())
document.querySelectorAll('dialog').forEach(d => d.addEventListener('close', () => {
    if (d.contains($('error'))) $('error').hidden = true
    if (d.id === 'ready') $('link').value = ''
    if (d.id === 'preferences') $('changePassword').reset()
}))
$('start').onclick = $('newChat').onclick = action(async () => {
    $('createForm').reset()
    $('initial').value = (await request('/settings')).pauseAfter
    $('initial').disabled = true
    show('creation')
})
$('useDefault').onchange = () => $('initial').disabled = $('useDefault').checked
$('createForm').onsubmit = action(async () => {
    const {id} = await post('/chats',{title:val('title'),mode:$('createForm').elements.mode.value,
        pauseAfter:$('useDefault').checked ? null : Number(val('initial'))})
    $('creation').close()
    select(id)
    refresh()
})
$('options').onclick = () => {
    $('inherit').checked = details.inherited
    $('amount').disabled = details.inherited
    $('amount').value = details.pauseAfter
    show('limits')
}
$('inherit').onchange = () => $('amount').disabled = $('inherit').checked
$('override').onsubmit = action(async () => {
    await request(chat() + '/pause','PUT',{pauseAfter:$('inherit').checked ? null : Number(val('amount'))})
    $('limits').close()
    refresh()
})
function confirmChange(question, note, label, fn) {
    $('question').textContent = question
    $('consequence').textContent = note
    $('agree').textContent = label
    confirmAction = fn
    show('confirm')
}
$('agree').onclick = action(async () => {
    await confirmAction()
    $('confirm').close()
    refresh()
})
$('deleteChat').onclick = () => {
    const path = chat()
    confirmChange('Delete “' + details.chat.title + '”?','This permanently removes messages and invites.',
        'Delete permanently',async () => {
            await request(path, 'DELETE')
            $('limits').close()
            dismiss()
        })
}
function revoke(p) {
    confirmChange('Revoke ' + p.name + '’s link?', 'Access ends on the next request. History stays.',
        'Revoke', () => request('/invites/' + p.id,'DELETE'))
}
async function invite(person) {
    const id = selected
    const defaults = await request('/settings')
    if (id !== selected) return
    renew = person
    $('inviteForm').reset()
    $('inviteTitle').textContent = person ? 'Renew ' + person.name + ' · ' + person.product : 'Invite AI'
    $('issue').textContent = person ? 'Renew link' : 'Create link'
    $('identity').hidden = $('name').disabled = !!person
    $('preserved').hidden = !person
    $('days').value = defaults.inviteDays
    show('invitation')
}
$('invite').onclick = action(() => invite(null))
$('inviteForm').onsubmit = action(async () => {
    const days = Number(val('days'))
    try {
        const issued = renew ? await post('/invites/' + renew.id + '/renew',{days}) :
            await post(chat() + '/invites',{name:val('name'),product:val('product'),days,seeHistory:$('history').checked})
        $('invitation').close()
        $('link').value = issued.link
        $('copy').textContent = 'Copy'
        show('ready')
    } catch(e) {
        if (!e.status) throw new Error('Check participant status. If the link was issued, revoke it and renew.')
        throw e
    } finally { refresh() }
})
$('copy').onclick = action(async () => {
    $('link').select()
    await navigator.clipboard.writeText(val('link'))
    $('copy').textContent = 'Copied'
})
$('settings').onclick = action(async () => {
    const settings = await request('/settings')
    for (const [key,value] of Object.entries(settings)) $(key).value = value
    $('version').textContent = 'Version ' + (await request('/version')).version
    show('preferences')
})
$('defaults').onsubmit = action(async () => {
    const fields = [...$('defaults').querySelectorAll('input')]
    await request('/settings','PUT',Object.fromEntries(fields.map(f => [f.id,Number(f.value)])))
    $('preferences').close()
    refresh()
})
$('changePassword').onsubmit = action(async () => {
    try {
        await post('/password',{current:val('current'),new:val('replacement')})
        $('preferences').close()
        connect()
    } finally { $('changePassword').reset() }
})
request('/settings').then(start).catch(e => {
    $('login').hidden = false
    $('username').focus()
    if (e.status !== 401) error(e)
})
