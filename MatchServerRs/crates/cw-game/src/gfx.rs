//! `GraphicValue` (GraphicValue.cs) and `Alpha` (Alpha.cs): piecewise-linear curves over the wall clock
//! (`Godot.Time.GetTicksUsec() / 1e6f`). The server reads them through `BaseNetPlayer.rightClick` (the `conc` skill aim release).

#[derive(Clone, Debug)]
pub struct GraphicValue { xy: Vec<(f32, f32)>, start_time: f32, prev_value: f32 }

impl Default for GraphicValue { fn default() -> Self { Self { xy: vec![(-1.0, -1.0)], start_time: -1.0, prev_value: -1.0 } } }

impl GraphicValue {
    /// `Init(v)`
    pub fn init(&mut self, v: &[(f32, f32)], now: f32) { self.start_time = now; self.prev_value = -1.0; self.xy = v.to_vec(); }
    /// `Get()`
    pub fn get(&self, now: f32) -> f32 {
        let num = now - self.start_time;
        if self.xy.is_empty() { return -3.0; }
        if self.xy[self.xy.len() - 1].0 < num { return -2.0; }
        for i in 1..self.xy.len() {
            if self.xy[i].0 > num {
                let num2 = (num - self.xy[i - 1].0) / (self.xy[i].0 - self.xy[i - 1].0);
                return self.xy[i - 1].1 + num2 * (self.xy[i].1 - self.xy[i - 1].1);
            }
        }
        -1.0
    }
}

#[derive(Clone, Debug)]
pub struct Alpha {
    gname: GraphicValue,
    showing: bool,
    hiding: bool,
    show_list: [(f32, f32); 4],
    hide_list: [(f32, f32); 3],
}

impl Default for Alpha {
    fn default() -> Self {
        Self { gname: GraphicValue::default(), showing: false, hiding: false,
            show_list: [(0.0, 0.0), (0.0, 0.0), (0.0, 1.0), (f32::MAX, 1.0)],
            hide_list: [(0.0, 1.0), (0.0, 1.0), (0.0, 0.0)] }
    }
}

impl Alpha {
    pub fn visibility_clean(&self, now: f32) -> f32 { self.gname.get(now).max(0.0) }
    pub fn visibility(&self, now: f32) -> f32 { self.gname.get(now) }
    pub fn visible(&self, now: f32) -> bool { self.gname.get(now) >= 0.0 }
    pub fn max_visible(&self, now: f32) -> bool { self.gname.get(now) == 1.0 }
    /// `Show(time, delay)`
    pub fn show(&mut self, time: f32, delay: f32, now: f32) {
        if !self.showing && !self.max_visible(now) {
            self.showing = true;
            self.hiding = false;
            self.show_list[1].0 = delay;
            self.show_list[2].0 = time + delay;
            let l = self.show_list;
            self.gname.init(&l, now);
        }
    }
    /// `Hide(time, delay)`
    pub fn hide(&mut self, time: f32, delay: f32, now: f32) {
        if !self.hiding && self.visible(now) {
            self.showing = false;
            self.hiding = true;
            let v = self.visibility(now);
            self.hide_list[0].1 = v;
            self.hide_list[1].1 = v;
            self.hide_list[1].0 = delay;
            self.hide_list[2].0 = time + delay;
            let l = self.hide_list;
            self.gname.init(&l, now);
            self.hide_list[0].1 = 1.0;
            self.hide_list[1].1 = 1.0;
        }
    }
}
