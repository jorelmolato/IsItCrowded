import { useCallback, useEffect, useState } from 'react'
import './App.css'

const manilaDate = () => {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Manila', year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(new Date())
  const get = type => parts.find(part => part.type === type).value
  return `${get('year')}-${get('month')}-${get('day')}`
}

const timeLabel = hour => `${hour % 12 || 12}:00 ${hour < 12 ? 'AM' : 'PM'}`
const itineraryTime = (hour, index) => {
  const minutes = hour * 60 + index * 90
  const h = Math.floor(minutes / 60) % 24
  return `${h % 12 || 12}:${String(minutes % 60).padStart(2, '0')} ${h < 12 ? 'AM' : 'PM'}${minutes >= 1440 ? ` (+${Math.floor(minutes / 1440)} day)` : ''}`
}
const crowdLabel = value => value < 35 ? 'Usually quiet' : value < 70 ? 'Usually moderate' : 'Usually busy'
const crowdClass = value => value < 35 ? 'quiet' : value < 70 ? 'moderate' : 'busy'

async function api(url, options) {
  const response = await fetch(url, options)
  if (!response.ok) {
    const body = await response.json().catch(() => null)
    throw new Error(body?.detail || body?.error || `Request failed (${response.status}).`)
  }
  return response.json()
}

function PlaceCard({ place, date, hour, selected, onToggle }) {
  const [forecast, setForecast] = useState(null)
  const [forecastError, setForecastError] = useState('')
  const [reports, setReports] = useState([])
  const [reportError, setReportError] = useState('')
  const [sending, setSending] = useState(false)

  const loadReports = useCallback(async (signal) => {
    try {
      const data = await api(`/api/reports/${encodeURIComponent(place.id)}`, { signal })
      setReports(data)
      setReportError('')
    } catch (error) {
      if (error.name !== 'AbortError') setReportError(error.message)
    }
  }, [place.id])

  useEffect(() => {
    const controller = new AbortController()
    api(`/api/forecast/${encodeURIComponent(place.id)}?date=${date}`, { signal: controller.signal })
      .then(setForecast)
      .catch(error => { if (error.name !== 'AbortError') setForecastError(error.message) })
    api(`/api/reports/${encodeURIComponent(place.id)}`, { signal: controller.signal })
      .then(data => { setReports(data); setReportError('') })
      .catch(error => { if (error.name !== 'AbortError') setReportError(error.message) })
    const timer = setInterval(() => loadReports(controller.signal), 60_000)
    return () => { controller.abort(); clearInterval(timer) }
  }, [place.id, date, loadReports])

  async function submitReport(level) {
    setSending(true)
    setReportError('')
    try {
      await api(`/api/reports/${encodeURIComponent(place.id)}`, {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ level }),
      })
      await loadReports()
    } catch (error) {
      setReportError(error.message)
    } finally {
      setSending(false)
    }
  }

  const score = forecast?.hours?.[hour]
  const quieter = forecast?.hours && Array.from({ length: 12 }, (_, i) => i + 9)
    .filter(h => forecast.hours[h] != null && score != null && forecast.hours[h] < score)
    .sort((a, b) => forecast.hours[a] - forecast.hours[b])[0]
  const counts = ['quiet', 'moderate', 'crowded'].map(level => `${reports.filter(r => r.level === level).length} ${level}`).join(' · ')

  return (
    <article className="place-card">
      <div className="card-top">
        <div className="place-icon" aria-hidden="true">{place.category.charAt(0).toUpperCase()}</div>
        <div className="place-heading">
          <div className="category">{place.category}</div>
          <h3>{place.name}</h3>
          <p>{place.address}</p>
        </div>
        <button className={`save-button ${selected ? 'saved' : ''}`} onClick={onToggle} aria-label={`${selected ? 'Remove' : 'Add'} ${place.name} ${selected ? 'from' : 'to'} itinerary`} aria-pressed={selected}>{selected ? '✓' : '+'}</button>
      </div>
      {place.source === 'Google Maps' && <div className="attribution">Place information: Google Maps {place.mapsUrl && <a href={place.mapsUrl} target="_blank" rel="noreferrer">View on Google Maps ↗</a>}</div>}
      <div className="forecast-block">
        <div className="forecast-header"><span>TYPICAL BUSYNESS · {timeLabel(hour)}</span><span>{forecast?.source || 'FORECAST'}</span></div>
        {forecastError ? <p className="error">{forecastError}</p> : !forecast ? <p className="muted">Loading forecast…</p> : score == null ? <p className="muted">Forecast unavailable at this time. Check opening hours.</p> : <>
          <div className="score-row"><span className={`status ${crowdClass(score)}`}><span className="status-dot" />{crowdLabel(score)}</span><strong>{score}<small>/ 100</small></strong></div>
          <div className="bar" aria-label={`${score} out of 100 relative busyness`}><span className={crowdClass(score)} style={{ width: `${score}%` }} /></div>
          <p className="forecast-note">{forecast.source === 'Demo' ? 'Illustrative data, not a real forecast.' : forecast.updatedAt ? `Forecast updated ${new Date(forecast.updatedAt).toLocaleDateString('en-PH', { timeZone: 'Asia/Manila' })}.` : 'Typical pattern, not a live count.'} {quieter != null && `Quieter around ${timeLabel(quieter)}; check opening hours.`}</p>
        </>}
      </div>
      <div className="report-block">
        <div className="report-title"><span>Visitor reports</span><span>LAST 2 HOURS</span></div>
        <p>{reports.length ? `${reports.length} reports: ${counts}` : 'No recent reports yet.'}</p>
        {reports.length > 0 && <p className="report-time">Latest: {new Date(reports[0].createdAt).toLocaleString('en-PH', { timeZone: 'Asia/Manila', dateStyle: 'medium', timeStyle: 'short' })} PHT</p>}
        <div className="report-actions"><span>There now?</span>{['quiet', 'moderate', 'crowded'].map(level => <button key={level} disabled={sending} onClick={() => submitReport(level)}>{level}</button>)}</div>
        {reportError && <p className="error" role="alert">{reportError}</p>}
      </div>
    </article>
  )
}

function App() {
  const [date, setDate] = useState(manilaDate)
  const [hour, setHour] = useState(14)
  const [query, setQuery] = useState('')
  const [search, setSearch] = useState('')
  const [places, setPlaces] = useState([])
  const [source, setSource] = useState('')
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(true)
  const [selected, setSelected] = useState([])

  useEffect(() => {
    const controller = new AbortController()
    api(`/api/places?q=${encodeURIComponent(search)}`, { signal: controller.signal })
      .then(data => { setPlaces(data.places); setSource(data.source) })
      .catch(err => { if (err.name !== 'AbortError') { setError(err.message); setPlaces([]) } })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })
    return () => controller.abort()
  }, [search])

  const toggle = place => setSelected(current => current.some(item => item.id === place.id)
    ? current.filter(item => item.id !== place.id) : [...current, place])

  return (
    <>
      <header className="site-header"><div className="shell nav">
        <a className="brand" href="#"><span className="brand-icon">◒</span><span>is it crowded<span className="brand-dot">.</span></span></a>
        <span className="header-location"><span>●</span> NUVALI, LAGUNA</span>
      </div></header>
      <main>
        <section className="hero"><div className="shell hero-content">
          <div className="eyebrow"><span /> YOUR NUVALI COMPANION</div>
          <h1>More exploring.<br /><em>Less crowding.</em></h1>
          <p>Find your moment in Nuvali. See typical busy times, hear from fellow visitors, and plan a better day out.</p>
          <div className="hero-meta"><span>◷ &nbsp; PLAN AHEAD</span><span>◎ &nbsp; VISITOR POWERED</span><span>↗ &nbsp; EXPLORE LOCAL</span></div>
          <div className="hero-art" aria-hidden="true"><div className="art-sun" /><div className="art-hill hill-one" /><div className="art-hill hill-two" /><div className="art-water" /><span>YOUR DAY, YOUR PACE</span></div>
        </div></section>
        <div className="shell content">
          <section className="controls" aria-label="Plan your visit">
            <div className="controls-intro"><span className="section-kicker">MAKE IT A GOOD DAY</span><h2>When are you going?</h2><p>All times shown in Philippine time.</p></div>
            <label>Date<input type="date" value={date} onChange={event => { if (event.target.value) setDate(event.target.value) }} /></label>
            <label>Time<select value={hour} onChange={event => setHour(Number(event.target.value))}>{Array.from({ length: 24 }, (_, i) => <option value={i} key={i}>{timeLabel(i)}</option>)}</select></label>
          </section>
          <div className="main-grid">
            <section className="explore">
              <div className="section-heading"><div><span className="section-kicker">FIND YOUR NEXT STOP</span><h2>Explore Nuvali <span className="count">{places.length}</span></h2><p>Discover places and pick a time that feels right.</p></div></div>
              <form className="search" onSubmit={event => { event.preventDefault(); const next = query.trim(); if (next !== search) { setLoading(true); setError(''); setSearch(next) } }}><span aria-hidden="true">⌕</span><input aria-label="Search places in Nuvali" placeholder="Search places in Nuvali..." value={query} maxLength={80} onChange={event => setQuery(event.target.value)} /><button type="submit">Search</button></form>
              {source === 'Demo' && <div className="notice"><strong>Demo mode.</strong> Places and forecasts are examples, not current crowd data. Visitor reports are real submissions to this local app.</div>}
              {source === 'Google Maps' && <div className="notice">Google Maps search is centered on Nuvali; verify a place is in your intended area. Forecasts are available only for verified BestTime mappings.</div>}
              {error && <p className="error" role="alert">{error}</p>}
              {loading ? <p className="empty">Finding places…</p> : !error && places.length === 0 ? <p className="empty">No places found. Try another search.</p> : <div className="cards">{places.map(place => <PlaceCard key={`${place.id}-${date}`} place={place} date={date} hour={hour} selected={selected.some(item => item.id === place.id)} onToggle={() => toggle(place)} />)}</div>}
            </section>
            <aside className="sidebar">
              <div className="itinerary"><div className="side-icon">✳</div><span className="section-kicker">A LITTLE PLAN GOES A LONG WAY</span><h2>Your day out</h2><p>Add places using the + button to build a simple itinerary.</p>
                {selected.length ? <><ol>{selected.map((place, index) => <li key={place.id}><div><strong>{place.name}</strong><span>{itineraryTime(hour, index)} · Stop {index + 1}</span></div><button onClick={() => toggle(place)} aria-label={`Remove ${place.name} from itinerary`}>×</button></li>)}</ol><p className="itinerary-note">Illustrative schedule: 90 minutes per stop, in the order added. It does not account for travel, opening hours or forecasts. Check before leaving.</p><button className="clear" onClick={() => setSelected([])}>Clear itinerary</button></> : <div className="itinerary-empty"><span>＋</span><strong>Your itinerary starts here</strong><small>Save a few spots to make a plan.</small></div>}
              </div>
              <div className="about"><span className="section-kicker">A NOTE ON THE NUMBERS</span><h3>Good to know</h3><p>Forecasts reflect a venue's usual pattern relative to its own busiest hour—not capacity or a live headcount. Visitor reports are unverified observations.</p></div>
            </aside>
          </div>
        </div>
      </main>
      <footer><div className="shell">Made for more mindful days out. <span>NUVALI, LAGUNA · PHILIPPINES</span></div></footer>
    </>
  )
}

export default App
