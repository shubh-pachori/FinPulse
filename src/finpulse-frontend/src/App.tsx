import React, { useState, useEffect } from 'react';
import { 
  AreaChart, Area, XAxis, YAxis, Tooltip, ResponsiveContainer,
  PieChart, Pie, Cell
} from 'recharts';
import { 
  TrendingUp, TrendingDown, Activity, Rss, Plus, 
  LogOut, RefreshCw
} from 'lucide-react';

const API_BASE = 'http://localhost:5249/api';

// Utility colors for charts
const COLORS = ['#8b5cf6', '#3b82f6', '#06b6d4', '#10b981', '#f59e0b', '#ec4899'];

export default function App() {
  const [token, setToken] = useState<string | null>(localStorage.getItem('token'));
  const [isLogin, setIsLogin] = useState(true);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [authError, setAuthError] = useState('');

  // Dashboard state
  const [portfolios, setPortfolios] = useState<any[]>([]);
  const [selectedPortfolioId, setSelectedPortfolioId] = useState<string>('');
  const [summary, setSummary] = useState<any>(null);
  const [sentimentIndicator, setSentimentIndicator] = useState<any>(null);
  const [articles, setArticles] = useState<any[]>([]);
  const [pollingActive, setPollingActive] = useState(true);

  // Form states
  const [newPortfolioName, setNewPortfolioName] = useState('');
  const [ticker, setTicker] = useState('AAPL');
  const [assetType, setAssetType] = useState('Stock');
  const [transactionType, setTransactionType] = useState('Buy');
  const [quantity, setQuantity] = useState('10');
  const [price, setPrice] = useState('180');
  const [txSuccess, setTxSuccess] = useState('');
  const [txError, setTxError] = useState('');

  // Auto-fill price suggestion based on ticker selection
  useEffect(() => {
    const prices: { [key: string]: string } = {
      AAPL: '180', MSFT: '420', GOOG: '170', AMZN: '185', NVDA: '900', TSLA: '175',
      BTC: '65000', ETH: '3500', SOL: '150', ADA: '0.45', DOGE: '0.15'
    };
    if (prices[ticker.toUpperCase()]) {
      setPrice(prices[ticker.toUpperCase()]);
    }
  }, [ticker]);

  // Sync token to localStorage
  useEffect(() => {
    if (token) {
      localStorage.setItem('token', token);
      fetchPortfolios();
      fetchSentiment();
    } else {
      localStorage.removeItem('token');
      setPortfolios([]);
      setSummary(null);
    }
  }, [token]);

  // Polling loop for prices/news updates
  useEffect(() => {
    if (!token || !selectedPortfolioId || !pollingActive) return;

    const interval = setInterval(() => {
      fetchPortfolioSummary(selectedPortfolioId);
      fetchSentiment();
    }, 10000); // Poll every 10 seconds

    return () => clearInterval(interval);
  }, [token, selectedPortfolioId, pollingActive]);

  const fetchPortfolios = async () => {
    try {
      const res = await fetch(`${API_BASE}/portfolio`, {
        headers: { 'Authorization': `Bearer ${token}` }
      });
      if (res.ok) {
        const data = await res.json();
        setPortfolios(data);
        if (data.length > 0 && !selectedPortfolioId) {
          setSelectedPortfolioId(data[0].id);
          fetchPortfolioSummary(data[0].id);
        }
      }
    } catch (e) {
      console.error(e);
    }
  };

  const fetchPortfolioSummary = async (id: string) => {
    if (!id) return;
    try {
      const res = await fetch(`${API_BASE}/portfolio/${id}/summary`, {
        headers: { 'Authorization': `Bearer ${token}` }
      });
      if (res.ok) {
        const data = await res.json();
        setSummary(data);
      }
    } catch (e) {
      console.error(e);
    }
  };

  const fetchSentiment = async () => {
    try {
      const indRes = await fetch(`${API_BASE}/sentiment/indicator`);
      if (indRes.ok) {
        const indData = await indRes.json();
        setSentimentIndicator(indData);
      }

      const artRes = await fetch(`${API_BASE}/sentiment`);
      if (artRes.ok) {
        const artData = await artRes.json();
        setArticles(artData);
      }
    } catch (e) {
      console.error(e);
    }
  };

  const handleAuth = async (e: React.FormEvent) => {
    e.preventDefault();
    setAuthError('');
    const endpoint = isLogin ? 'login' : 'register';
    try {
      const res = await fetch(`${API_BASE}/auth/${endpoint}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email, password })
      });

      const data = await res.json();
      if (!res.ok) {
        setAuthError(data || 'Authentication failed.');
        return;
      }

      if (isLogin) {
        setToken(data.token);
      } else {
        setIsLogin(true);
        setAuthError('Registration successful. Please login.');
      }
    } catch (e) {
      setAuthError('Server connection error.');
    }
  };

  const handleCreatePortfolio = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newPortfolioName) return;
    try {
      const res = await fetch(`${API_BASE}/portfolio`, {
        method: 'POST',
        headers: { 
          'Content-Type': 'application/json',
          'Authorization': `Bearer ${token}`
        },
        body: JSON.stringify(newPortfolioName)
      });
      if (res.ok) {
        setNewPortfolioName('');
        fetchPortfolios();
      }
    } catch (e) {
      console.error(e);
    }
  };

  const handleTransaction = async (e: React.FormEvent) => {
    e.preventDefault();
    setTxError('');
    setTxSuccess('');
    try {
      const res = await fetch(`${API_BASE}/asset/transaction`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'Authorization': `Bearer ${token}`
        },
        body: JSON.stringify({
          portfolioId: selectedPortfolioId,
          ticker: ticker.toUpperCase(),
          assetType,
          transactionType,
          quantity: parseFloat(quantity),
          pricePerUnit: parseFloat(price)
        })
      });

      const data = await res.json();
      if (!res.ok) {
        setTxError(data.message || 'Transaction failed.');
        return;
      }

      setTxSuccess(data.message || 'Transaction recorded.');
      fetchPortfolioSummary(selectedPortfolioId);
    } catch (e) {
      setTxError('Network error recording transaction.');
    }
  };

  const handleLogout = () => {
    setToken(null);
    localStorage.removeItem('token');
  };

  if (!token) {
    return (
      <div className="auth-container">
        <div className="glass-card auth-card fade-in">
          <div className="auth-header">
            <h1 style={{ margin: '0 0 10px 0', background: 'linear-gradient(135deg, #a78bfa, #3b82f6)', WebkitBackgroundClip: 'text', WebkitTextFillColor: 'transparent', fontWeight: 800 }}>FinPulse</h1>
            <h2>{isLogin ? 'Welcome Back' : 'Create Account'}</h2>
            <p>{isLogin ? 'Sign in to track your assets in real-time' : 'Get started with portfolio sentiment tracking'}</p>
          </div>
          {authError && <div style={{ color: 'var(--danger-red)', fontSize: '14px', background: 'rgba(239, 68, 68, 0.1)', border: '1px solid rgba(239, 68, 68, 0.2)', padding: '10px', borderRadius: '8px', textAlign: 'center' }}>{authError}</div>}
          <form onSubmit={handleAuth} style={{ display: 'flex', flexDirection: 'column', gap: '15px' }}>
            <div className="input-group">
              <label>Email Address</label>
              <input type="email" value={email} onChange={e => setEmail(e.target.value)} placeholder="name@company.com" required />
            </div>
            <div className="input-group">
              <label>Password</label>
              <input type="password" value={password} onChange={e => setPassword(e.target.value)} placeholder="••••••••" required />
            </div>
            <button type="submit" style={{ marginTop: '10px' }}>{isLogin ? 'Sign In' : 'Sign Up'}</button>
          </form>
          <div className="auth-toggle" onClick={() => setIsLogin(!isLogin)}>
            {isLogin ? "Don't have an account? " : "Already have an account? "}
            <span>{isLogin ? 'Sign Up' : 'Log In'}</span>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="app-container">
      {/* Sidebar */}
      <aside className="sidebar">
        <div className="sidebar-logo">
          <Activity size={28} className="glow-text-purple" style={{ color: 'var(--accent-purple)' }} />
          <span>FinPulse</span>
        </div>

        <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
          <span style={{ fontSize: '12px', fontWeight: 700, color: 'var(--text-muted)', textTransform: 'uppercase' }}>Portfolios</span>
          <select 
            value={selectedPortfolioId} 
            onChange={e => {
              setSelectedPortfolioId(e.target.value);
              fetchPortfolioSummary(e.target.value);
            }}
            style={{ width: '100%' }}
          >
            {portfolios.map(p => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
          </select>
        </div>

        <form onSubmit={handleCreatePortfolio} style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
          <input 
            type="text" 
            placeholder="New Portfolio Name..." 
            value={newPortfolioName} 
            onChange={e => setNewPortfolioName(e.target.value)}
            style={{ padding: '10px', fontSize: '13px' }}
          />
          <button type="submit" style={{ padding: '8px', fontSize: '13px' }}>
            <Plus size={16} /> Create
          </button>
        </form>

        <div style={{ marginTop: 'auto', display: 'flex', flexDirection: 'column', gap: '15px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px', fontSize: '14px', color: 'var(--text-secondary)' }}>
            <div style={{ width: '8px', height: '8px', borderRadius: '50%', background: pollingActive ? 'var(--success-green)' : 'var(--text-muted)', boxShadow: pollingActive ? '0 0 8px var(--success-green)' : 'none' }}></div>
            <span>{pollingActive ? 'Real-Time Updates Active' : 'Updates Paused'}</span>
          </div>
          <button onClick={() => setPollingActive(!pollingActive)} className="secondary" style={{ padding: '8px 12px', fontSize: '13px' }}>
            <RefreshCw size={14} className={pollingActive ? 'spin-anim' : ''} /> {pollingActive ? 'Pause Polling' : 'Resume Polling'}
          </button>
          <button onClick={handleLogout} className="secondary" style={{ padding: '10px' }}>
            <LogOut size={16} /> Log Out
          </button>
        </div>
      </aside>

      {/* Main Content */}
      <main className="main-content fade-in">
        <header className="dashboard-header">
          <div className="header-title">
            <h1>{summary?.portfolioName || 'Dashboard'}</h1>
            <p>Aggregate assets, metrics, and real-time financial sentiment analysis</p>
          </div>
          <button onClick={() => { fetchPortfolioSummary(selectedPortfolioId); fetchSentiment(); }} className="secondary">
            <RefreshCw size={18} /> Refresh
          </button>
        </header>

        {/* Metrics Bar */}
        <div className="metrics-grid">
          <div className="glass-card metric-card">
            <span className="title">Portfolio Value</span>
            <span className="value">${summary?.totalCurrentValue ? summary.totalCurrentValue.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : '0.00'}</span>
            <span className={`change ${summary?.totalProfitLoss >= 0 ? 'positive' : 'negative'}`}>
              {summary?.totalProfitLoss >= 0 ? <TrendingUp size={16} /> : <TrendingDown size={16} />}
              ${summary?.totalProfitLoss ? Math.abs(summary.totalProfitLoss).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : '0.00'}
            </span>
          </div>

          <div className="glass-card metric-card">
            <span className="title">CAGR</span>
            <span className="value">{summary?.cagr ? `${summary.cagr.toFixed(2)}%` : '0.00%'}</span>
            <span className="change" style={{ color: 'var(--text-secondary)' }}>Compound Annual Growth</span>
          </div>

          <div className="glass-card metric-card">
            <span className="title">Volatility</span>
            <span className="value">{summary?.volatility ? `${(summary.volatility * 100).toFixed(2)}%` : '0.00%'}</span>
            <span className="change" style={{ color: 'var(--text-secondary)' }}>Log returns std. dev.</span>
          </div>

          <div className="glass-card metric-card">
            <span className="title">Sentiment Indicator</span>
            <span className="value" style={{ 
              color: sentimentIndicator?.label === 'Positive' ? 'var(--success-green)' : 
                     sentimentIndicator?.label === 'Negative' ? 'var(--danger-red)' : 'var(--text-primary)'
            }}>
              {sentimentIndicator?.label || 'Neutral'}
            </span>
            <span className="change" style={{ color: 'var(--text-secondary)' }}>
              Avg Score: {sentimentIndicator?.averageScore ?? '0.0'} ({sentimentIndicator?.articleCount ?? 0} news articles)
            </span>
          </div>
        </div>

        {/* Charts & Allocations */}
        <div className="charts-grid">
          {/* Net Worth Area Chart */}
          <div className="glass-card" style={{ height: '350px' }}>
            <h3 style={{ margin: '0 0 15px 0', fontSize: '18px', fontWeight: 600 }}>Historical Net Worth (30 Days)</h3>
            {summary?.history && summary.history.length > 0 ? (
              <ResponsiveContainer width="100%" height="90%">
                <AreaChart data={summary.history}>
                  <defs>
                    <linearGradient id="colorValue" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="5%" stopColor="var(--accent-purple)" stopOpacity={0.4}/>
                      <stop offset="95%" stopColor="var(--accent-purple)" stopOpacity={0}/>
                    </linearGradient>
                  </defs>
                  <XAxis dataKey="date" stroke="var(--text-muted)" fontSize={12} tickLine={false} />
                  <YAxis stroke="var(--text-muted)" fontSize={12} tickLine={false} domain={['auto', 'auto']} />
                  <Tooltip contentStyle={{ backgroundColor: 'var(--bg-secondary)', borderColor: 'var(--glass-border)', borderRadius: '8px' }} />
                  <Area type="monotone" dataKey="amount" stroke="var(--accent-purple)" strokeWidth={2} fillOpacity={1} fill="url(#colorValue)" />
                </AreaChart>
              </ResponsiveContainer>
            ) : (
              <div style={{ display: 'flex', alignItems: 'center', justifyItems: 'center', height: '80%', color: 'var(--text-secondary)', fontSize: '15px' }}>
                Ingesting initial price ticks and SQS rebalance events. Recalculating history...
              </div>
            )}
          </div>

          {/* Allocation Pie Chart */}
          <div className="glass-card" style={{ height: '350px' }}>
            <h3 style={{ margin: '0 0 15px 0', fontSize: '18px', fontWeight: 600 }}>Asset Allocation</h3>
            {summary?.allocations && summary.allocations.length > 0 ? (
              <ResponsiveContainer width="100%" height="90%">
                <PieChart>
                  <Pie
                    data={summary.allocations}
                    cx="50%"
                    cy="45%"
                    innerRadius={60}
                    outerRadius={90}
                    paddingAngle={3}
                    dataKey="currentValue"
                    nameKey="ticker"
                  >
                    {summary.allocations.map((_: any, index: number) => (
                      <Cell key={`cell-${index}`} fill={COLORS[index % COLORS.length]} />
                    ))}
                  </Pie>
                  <Tooltip contentStyle={{ backgroundColor: 'var(--bg-secondary)', borderColor: 'var(--glass-border)', borderRadius: '8px' }} />
                </PieChart>
              </ResponsiveContainer>
            ) : (
              <div style={{ display: 'flex', alignItems: 'center', justifyItems: 'center', height: '80%', color: 'var(--text-secondary)', fontSize: '15px' }}>
                No assets in portfolio yet. Record a transaction to begin.
              </div>
            )}
          </div>
        </div>

        {/* Transactions & Asset Holdings */}
        <div style={{ display: 'grid', gridTemplateColumns: '1.8fr 1.2fr', gap: '24px' }}>
          
          {/* Asset Holdings */}
          <div className="glass-card">
            <h3 style={{ margin: '0 0 20px 0', fontSize: '18px', fontWeight: 600 }}>Your Asset Holdings</h3>
            {summary?.allocations && summary.allocations.length > 0 ? (
              <div className="assets-table-container">
                <table className="assets-table">
                  <thead>
                    <tr>
                      <th>Asset</th>
                      <th>Type</th>
                      <th>Quantity</th>
                      <th>Avg Buy Price</th>
                      <th>Current Price</th>
                      <th>Profit / Loss</th>
                    </tr>
                  </thead>
                  <tbody>
                    {summary.allocations.map((asset: any) => (
                      <tr key={asset.ticker}>
                        <td><span className="ticker-badge">{asset.ticker}</span></td>
                        <td>{asset.type}</td>
                        <td>{asset.quantity}</td>
                        <td>${asset.averageBuyPrice.toLocaleString(undefined, { minimumFractionDigits: 2 })}</td>
                        <td>${asset.currentPrice.toLocaleString(undefined, { minimumFractionDigits: 2 })}</td>
                        <td style={{ color: asset.profitLoss >= 0 ? 'var(--success-green)' : 'var(--danger-red)' }}>
                          {asset.profitLoss >= 0 ? '+' : ''}${asset.profitLoss.toLocaleString(undefined, { minimumFractionDigits: 2 })}
                          <span style={{ fontSize: '11px', marginLeft: '5px' }}>
                            ({asset.profitLossPercentage >= 0 ? '+' : ''}{asset.profitLossPercentage.toFixed(2)}%)
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <p style={{ color: 'var(--text-secondary)' }}>Record a transaction on the right to start building your portfolio.</p>
            )}
          </div>

          {/* Record Transaction Form */}
          <div className="glass-card">
            <h3 style={{ margin: '0 0 20px 0', fontSize: '18px', fontWeight: 600 }}>Record Transaction</h3>
            {txSuccess && <div style={{ color: 'var(--success-green)', fontSize: '14px', background: 'rgba(16, 185, 129, 0.1)', border: '1px solid rgba(16, 185, 129, 0.2)', padding: '10px', borderRadius: '8px', marginBottom: '15px' }}>{txSuccess}</div>}
            {txError && <div style={{ color: 'var(--danger-red)', fontSize: '14px', background: 'rgba(239, 68, 68, 0.1)', border: '1px solid rgba(239, 68, 68, 0.2)', padding: '10px', borderRadius: '8px', marginBottom: '15px' }}>{txError}</div>}
            
            <form onSubmit={handleTransaction} style={{ display: 'flex', flexDirection: 'column', gap: '15px' }}>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '10px' }}>
                <div className="input-group">
                  <label>Ticker Symbol</label>
                  <select value={ticker} onChange={e => setTicker(e.target.value)}>
                    <optgroup label="Stocks">
                      <option value="AAPL">AAPL</option>
                      <option value="MSFT">MSFT</option>
                      <option value="GOOG">GOOG</option>
                      <option value="AMZN">AMZN</option>
                      <option value="NVDA">NVDA</option>
                      <option value="TSLA">TSLA</option>
                    </optgroup>
                    <optgroup label="Cryptocurrency">
                      <option value="BTC">BTC</option>
                      <option value="ETH">ETH</option>
                      <option value="SOL">SOL</option>
                      <option value="ADA">ADA</option>
                      <option value="DOGE">DOGE</option>
                    </optgroup>
                  </select>
                </div>

                <div className="input-group">
                  <label>Asset Type</label>
                  <select value={assetType} onChange={e => setAssetType(e.target.value)}>
                    <option value="Stock">Stock</option>
                    <option value="Crypto">Crypto</option>
                  </select>
                </div>
              </div>

              <div style={{ display: 'grid', gridTemplateColumns: '1.2fr 0.8fr', gap: '10px' }}>
                <div className="input-group">
                  <label>Price (USD)</label>
                  <input type="number" step="any" value={price} onChange={e => setPrice(e.target.value)} required />
                </div>

                <div className="input-group">
                  <label>Type</label>
                  <select value={transactionType} onChange={e => setTransactionType(e.target.value)}>
                    <option value="Buy">Buy</option>
                    <option value="Sell">Sell</option>
                  </select>
                </div>
              </div>

              <div className="input-group">
                <label>Quantity</label>
                <input type="number" step="any" value={quantity} onChange={e => setQuantity(e.target.value)} required />
              </div>

              <button type="submit" style={{ marginTop: '10px' }}>Record Trade</button>
            </form>
          </div>
        </div>

        {/* Sentiment Feed */}
        <div className="glass-card">
          <h3 style={{ margin: '0 0 20px 0', fontSize: '18px', fontWeight: 600, display: 'flex', alignItems: 'center', gap: '10px' }}>
            <Rss size={20} style={{ color: 'var(--accent-purple)' }} /> Financial News Sentiment Stream
          </h3>
          <div className="news-feed">
            {articles.map((item: any) => (
              <div key={item.id} className="news-item">
                <div className="news-meta">
                  <span>{item.source}</span>
                  <span>{new Date(item.publishedDate).toLocaleString()}</span>
                </div>
                <a href={item.articleUrl} target="_blank" rel="noopener noreferrer" className="news-title">
                  {item.title}
                </a>
                <p className="news-summary">{item.summary}</p>
                <div className={`news-sentiment ${item.sentimentLabel.toLowerCase()}`}>
                  <span>Sentiment Score: {item.sentimentScore.toFixed(2)}</span>
                  <span>({item.sentimentLabel})</span>
                </div>
              </div>
            ))}
            {articles.length === 0 && (
              <p style={{ color: 'var(--text-secondary)' }}>Polling external financial RSS feeds and applying sentiment analysis. Stream will update shortly...</p>
            )}
          </div>
        </div>
      </main>
    </div>
  );
}
