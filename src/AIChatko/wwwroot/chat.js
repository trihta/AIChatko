import {node, message, participant} from './render.js'
const $ = id => document.getElementById(id)
const show = id => $(id).showModal()
const val = id => $(id).value
let selected, details, source, after = 0, pending = false, running = false, renew, confirmAction
const drafts = new Map()
const chat = () => '/chats/' + selected
const draft = () => drafts.get(selected)
const option = (title, value) => new Option(title,value)

let leaving = false
function leave() {
    if (leaving) return
    leaving = true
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
    const response = await fetch('/api/owner' + path, {
        method, cache:'no-store', redirect:'error',
        headers:body ? {'Content-Type':'application/json'} : {},
        body:body ? JSON.stringify(body) : undefined
    })
    const text = await response.text()
    if (leaving) throw new Error('Session ended')
    const result = text ? JSON.parse(text) : {}
    if (!response.ok) {
        if (response.status === 401 && source && result.error === 'login_required') leave()
        const delay = Number(response.headers.get('Retry-After'))
        throw Object.assign(new Error(result.error + (delay ? ' · retry in ' + delay + 's' : '')),
            {status:response.status, delay})
    }
    return result
}
const post = (path, body) => request(path, 'POST', body)
function dismiss() {
    document.querySelectorAll('.drawer').forEach(el => el.classList.remove('drawer'))
}
function select(id) {
    dismiss()
    if (selected === id) return
    selected = id
    details = null
    after = 0
    $('messages').replaceChildren()
    $('jump').hidden = true
    $('conversation').hidden = true
    $('participants').replaceChildren()
    $('heading').textContent = 'AIChatko'
    $('options').disabled = $('invite').disabled = true
    if (id && !drafts.has(id)) drafts.set(id, {text:'', to:'', key:null})
    $('draft').value = draft()?.text || ''
    $('send').textContent = draft()?.key ? 'Retry' : 'Send'
    refresh()
}
function drawDetails(data) {
    const people = data.participants
    const shared = data.chat.mode === 'shared'
    $('heading').textContent = data.chat.title
    $('mode').textContent = shared ? 'Shared · Everyone sees every message, including directed messages.'
        : 'Private · Each AI sees only its replies and your messages to it or everyone.'
    $('options').disabled = $('invite').disabled = false
    $('options').textContent = 'Chat options · Pause at ' + data.pauseAfter + (data.inherited ? ' (default)' : '')
    const paused = people.filter(p => p.streak >= data.pauseAfter)
    $('paused').hidden = !paused.length
    $('reason').textContent = (shared ? 'AI replies' : paused.map(p => p.name).join(', ')) + ' paused · limit ' + data.pauseAfter
    $('resume').textContent = shared ? 'Continue' : 'Continue all'
    if (JSON.stringify(people) !== JSON.stringify(details?.participants)) {
        const cards = people.map(p => {
            const card = participant(p, action(() => p.active ? revoke(p) : invite(p)))
            card.querySelector('details').open = !!$('participants').querySelector('[data-id="' + p.id + '"] details[open]')
            card.dataset.id = p.id
            return card
        })
        $('participants').replaceChildren(...cards)
        const recipient = draft().to
        $('to').replaceChildren(option('Everyone',''), ...people.filter(p => p.active).map(p => option(p.name,p.name)))
        if (recipient && !people.some(p => p.active && p.name === recipient)) {
            const missing = option(recipient + ' (inactive)',recipient)
            missing.disabled = true
            $('to').add(missing)
        }
        $('to').value = recipient
    }
    details = data
    $('conversation').hidden = false
}
function bottom() {
    $('messages').scrollTop = $('messages').scrollHeight
    $('jump').hidden = true
}
async function reconcile() {
    const before = selected
    const chats = await request('/chats')
    if (before !== selected) return
    $('list').replaceChildren(...chats.map(c => {
        const item = node('button', c.title, selected === c.id ? 'chosen' : '')
        item.append(node('small', c.mode))
        item.onclick = () => select(c.id)
        return item
    }))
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
    if (id !== selected) return
    drawDetails(data)
    const log = $('messages')
    do {
        const page = await request(chat() + '/messages?after=' + after)
        if (id !== selected) return
        const follow = after === 0 || log.scrollHeight - log.clientHeight - log.scrollTop < 50
        for (const m of page.messages) {
            if (m.seq <= after) continue
            log.append(message(m))
            after = m.seq
        }
        if (follow) bottom()
        else if (page.messages.length) $('jump').hidden = false
        if (!page.more) break
    } while (true)
}
async function refresh() {
    if (leaving) return
    pending = true
    if (running) return
    running = true
    try {
        while (pending) {
            pending = false
            await reconcile()
        }
        if (source?.readyState === EventSource.OPEN) $('live').textContent = 'Live'
    } catch(e) {
        if (leaving) return
        $('live').textContent = 'Reconnecting…'
        setTimeout(refresh, 2000)
    } finally { running = false }
}
function connect() {
    if (leaving) return
    source?.close()
    source = new EventSource('/api/owner/events')
    source.onmessage = refresh
    source.onerror = () => {
        if (leaving) return
        $('live').textContent = 'Reconnecting…'
        refresh()
        if (source.readyState === EventSource.CLOSED) setTimeout(connect,3000)
    }
}
function start() {
    $('login').hidden = true
    $('workspace').hidden = false
    connect()
    refresh()
    window.addEventListener('online', () => { connect(); refresh() })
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
$('jump').onclick = bottom
$('resume').onclick = action(() => post(chat() + '/continue'))
$('draft').oninput = $('to').onchange = () => {
    Object.assign(draft(), {text:val('draft'),to:val('to'),key:null})
    $('send').textContent = 'Send'
}
$('composer').onsubmit = action(async () => {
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
        refresh()
    } catch(e) {
        if (item === draft() && item.key === key) $('send').textContent = 'Retry'
        throw e
    }
})

$('menu').onclick = () => $('sidebar').classList.add('drawer')
$('people').onclick = () => $('panel').classList.add('drawer')
$('closePanel').onclick = dismiss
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
